using System.Runtime.InteropServices;
using System.Text;

namespace PrinterShareFixer.Cli;

/// <summary>为 WinExe 的 CLI 模式提供可用的标准控制台句柄。</summary>
internal sealed class WindowsConsoleSession : IDisposable
{
    private const uint AttachParentProcess = 0xFFFFFFFF;
    private const int StdInputHandle = -10;
    private const int StdOutputHandle = -11;
    private const int StdErrorHandle = -12;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const int ErrorAccessDenied = 5;
    private static readonly IntPtr InvalidHandleValue = new(-1);

    private readonly TextWriter _originalOut;
    private readonly TextWriter _originalError;
    private readonly TextReader _originalIn;
    private readonly Encoding _originalOutputEncoding;
    private readonly Encoding _originalInputEncoding;
    private readonly IntPtr _originalStdOut;
    private readonly IntPtr _originalStdErr;
    private readonly IntPtr _originalStdIn;
    private readonly List<IntPtr> _createdHandles = [];
    private readonly CancellationTokenSource _cancellation = new();
    private int _cancelCount;
    private bool _disposed;

    private WindowsConsoleSession()
    {
        _originalOut = Console.Out;
        _originalError = Console.Error;
        _originalIn = Console.In;
        _originalOutputEncoding = TryGetEncoding(static () => Console.OutputEncoding);
        _originalInputEncoding = TryGetEncoding(static () => Console.InputEncoding);
        _originalStdOut = GetStdHandle(StdOutputHandle);
        _originalStdErr = GetStdHandle(StdErrorHandle);
        _originalStdIn = GetStdHandle(StdInputHandle);
    }

    public static WindowsConsoleSession Enter()
    {
        var session = new WindowsConsoleSession();
        session.Connect();
        Console.CancelKeyPress += session.OnCancelKeyPress;
        return session;
    }

    public CancellationToken CancellationToken => _cancellation.Token;

    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        if (Interlocked.Increment(ref _cancelCount) == 1)
        {
            _cancellation.Cancel();
            return;
        }

        Environment.Exit(130);
    }

    private void Connect()
    {
        var stdout = EnsureHandle(_originalStdOut, StdOutputHandle, "CONOUT$");
        var stderr = EnsureHandle(_originalStdErr, StdErrorHandle, "CONOUT$");
        var stdin = EnsureHandle(_originalStdIn, StdInputHandle, "CONIN$");

        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        Console.SetOut(CreateWriter(stdout, utf8));
        Console.SetError(CreateWriter(stderr, utf8));
        Console.SetIn(CreateReader(stdin, utf8));
        TrySetEncoding(static value => Console.OutputEncoding = value, utf8);
        TrySetEncoding(static value => Console.InputEncoding = value, utf8);

        if (int.TryParse(Environment.GetEnvironmentVariable("PSF_TEST_CANCEL_AFTER_MS"), out var delay) && delay > 0)
        {
            _ = CancelAfterDelayAsync(delay);
        }
    }

    private async Task CancelAfterDelayAsync(int delayMilliseconds)
    {
        await Task.Delay(delayMilliseconds).ConfigureAwait(false);
        if (!_disposed)
        {
            _cancellation.Cancel();
        }
    }

    private IntPtr EnsureHandle(IntPtr current, int standardHandle, string deviceName)
    {
        if (IsUsable(current))
        {
            return current;
        }

        if (!AttachConsole(AttachParentProcess))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != ErrorAccessDenied)
            {
                AllocConsole();
            }
        }

        current = GetStdHandle(standardHandle);
        if (IsUsable(current))
        {
            return current;
        }

        var handle = CreateFileW(
            deviceName,
            GenericRead | GenericWrite,
            FileShareRead | FileShareWrite,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);
        if (handle == InvalidHandleValue || handle == IntPtr.Zero)
        {
            throw new IOException($"Unable to open console device {deviceName}. Win32 error: {Marshal.GetLastWin32Error()}");
        }

        _createdHandles.Add(handle);
        SetStdHandle(standardHandle, handle);
        return handle;
    }

    private static bool IsUsable(IntPtr handle) =>
        handle != IntPtr.Zero && handle != InvalidHandleValue && GetFileType(handle) != 0;

    private static Encoding TryGetEncoding(Func<Encoding> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
    }

    private static void TrySetEncoding(Action<Encoding> setter, Encoding encoding)
    {
        try
        {
            setter(encoding);
        }
        catch
        {
            // A redirected or closing console may reject encoding changes.
        }
    }

    private static StreamWriter CreateWriter(IntPtr handle, Encoding encoding) => new(
        new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(handle, ownsHandle: false), FileAccess.Write),
        encoding,
        bufferSize: 4096,
        leaveOpen: false)
    {
        AutoFlush = true,
    };

    private static StreamReader CreateReader(IntPtr handle, Encoding encoding) => new(
        new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(handle, ownsHandle: false), FileAccess.Read),
        encoding,
        detectEncodingFromByteOrderMarks: true);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Console.CancelKeyPress -= OnCancelKeyPress;
        _cancellation.Dispose();
        try
        {
            Console.Out.Flush();
            Console.Error.Flush();
        }
        catch
        {
            // Console handles may already be closed during process shutdown.
        }

        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
        Console.SetIn(_originalIn);
        TrySetEncoding(static value => Console.OutputEncoding = value, _originalOutputEncoding);
        TrySetEncoding(static value => Console.InputEncoding = value, _originalInputEncoding);

        SetStdHandle(StdOutputHandle, _originalStdOut);
        SetStdHandle(StdErrorHandle, _originalStdErr);
        SetStdHandle(StdInputHandle, _originalStdIn);

        foreach (var handle in _createdHandles)
        {
            CloseHandle(handle);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllocConsole();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int standardHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetStdHandle(int standardHandle, IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetFileType(IntPtr fileHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
