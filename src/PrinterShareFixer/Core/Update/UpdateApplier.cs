using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using PrinterShareFixer.Core.Runtime;

namespace PrinterShareFixer.Core.Update;

/// <summary>更新模式（--apply-update）的请求参数。</summary>
public sealed record UpdaterRequest(
    string StagedAppDirectory,
    string TargetAppDirectory,
    int WaitProcessId,
    bool Relaunch);

internal sealed record UpdateDirectoryResult(string BackupPath, string TargetApplicationPath, string? RelaunchError);

/// <summary>
/// 真正执行替换的那部分：等主程序退出 → 复制新版本 → 备份旧版本 → 切换 → 重新启动。
/// 全过程写日志到 %ProgramData%\PrinterShareFixer\Logs\update-*.log，失败会回滚并弹提示。
/// </summary>
public static class UpdateApplier
{
    public const int RestartFailedExitCode = 3;

    public static bool TryParse(string[] args, out UpdaterRequest? request)
    {
        request = null;
        string? staged = null;
        string? target = null;
        var waitPid = 0;
        var relaunch = true;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--apply-update":
                    if (i + 1 < args.Length) { staged = args[++i]; }
                    break;
                case "--target":
                    if (i + 1 < args.Length) { target = args[++i]; }
                    break;
                case "--wait-pid":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out var pid)) { waitPid = pid; }
                    break;
                case "--no-relaunch":
                    relaunch = false;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(staged) || string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        request = new UpdaterRequest(staged, target, waitPid, relaunch);
        return true;
    }

    /// <summary>从已安装的程序里启动更新程序；用新版本目录里的 exe，避免自己正在被替换。</summary>
    public static Process StartUpdater(string stagedAppDirectory, string targetAppDirectory, bool relaunch)
    {
        var exe = Path.Combine(stagedAppDirectory, "PrinterShareFixer.exe");
        if (!File.Exists(exe))
        {
            throw new InvalidOperationException("暂存目录里没有 PrinterShareFixer.exe。");
        }

        var arguments =
            $"--apply-update \"{stagedAppDirectory}\" --target \"{targetAppDirectory}\" --wait-pid {Environment.ProcessId}" +
            (relaunch ? string.Empty : " --no-relaunch");

        var info = new ProcessStartInfo(exe, arguments)
        {
            UseShellExecute = false,
            WorkingDirectory = stagedAppDirectory,
        };

        return Process.Start(info) ?? throw new InvalidOperationException("无法启动更新程序。");
    }

    public static int Apply(UpdaterRequest request)
    {
        var logPath = Path.Combine(AppPaths.EnsureLogDirectory(), $"update-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        void Log(string message)
        {
            try
            {
                File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch
            {
                // 日志失败不影响更新
            }
        }

        Log($"更新开始：暂存={request.StagedAppDirectory} 目标={request.TargetAppDirectory} 等待进程={request.WaitProcessId} 自动重启={request.Relaunch}");

        try
        {
            if (request.WaitProcessId > 0)
            {
                WaitForExit(request.WaitProcessId, TimeSpan.FromMinutes(3), Log);
            }

            var result = ApplyDirectories(
                request.StagedAppDirectory,
                request.TargetAppDirectory,
                request.Relaunch,
                Log);

            if (result.RelaunchError is not null)
            {
                Log($"更新已安装，但自动重启失败：{result.RelaunchError}");
                ShowMessage(
                    $"新版本已经安装，但无法自动重新启动。\n\n" +
                    $"请手动运行：{result.TargetApplicationPath}\n" +
                    $"更新备份：{result.BackupPath}\n" +
                    $"详细日志：{logPath}",
                    error: true);
                return RestartFailedExitCode;
            }

            Log("更新完成");
            return 0;
        }
        catch (Exception ex)
        {
            Log($"更新失败：{ex}");
            ShowMessage(
                $"自动更新失败：{ex.Message}\n\n" +
                "原来的程序目录没有被破坏，可以手动下载新版本解压覆盖。\n" +
                $"详细日志：{logPath}",
                error: true);
            return 1;
        }
    }

    internal static UpdateDirectoryResult ApplyDirectories(
        string stagedAppDirectory,
        string targetAppDirectory,
        bool relaunch,
        Action<string> log,
        Action<string, string>? moveDirectory = null,
        Func<string, bool>? startApplication = null)
    {
        moveDirectory ??= Directory.Move;
        var staged = Path.GetFullPath(stagedAppDirectory).TrimEnd(Path.DirectorySeparatorChar);
        var target = Path.GetFullPath(targetAppDirectory).TrimEnd(Path.DirectorySeparatorChar);

        var updateRoot = Path.GetFullPath(UpdateDownloader.StagingRootDirectory).TrimEnd(Path.DirectorySeparatorChar);
        if (!IsSameOrNested(staged, updateRoot))
        {
            throw new InvalidOperationException("暂存目录必须位于应用的更新临时目录中。");
        }

        if (!Directory.Exists(target))
        {
            throw new InvalidOperationException($"目标目录不存在：{target}");
        }

        EnsureProductFiles(staged, "暂存目录");
        EnsureProductFiles(target, "目标目录");

        if (IsSameOrNested(staged, target) || IsSameOrNested(target, staged))
        {
            throw new InvalidOperationException("暂存目录和目标目录不能互相包含。");
        }

        var parent = Path.GetDirectoryName(target)
            ?? throw new InvalidOperationException("无法确定目标目录的上级目录。");
        var name = Path.GetFileName(target);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var incoming = Path.Combine(parent, $"{name}.new-{stamp}");
        var backup = Path.Combine(parent, $"{name}.old-{stamp}");

        log($"复制新版本到 {incoming}");
        CopyDirectory(staged, incoming);

        log($"备份当前版本到 {backup}");
        moveDirectory(target, backup);

        try
        {
            log("切换到新版本");
            moveDirectory(incoming, target);
        }
        catch
        {
            log("切换失败，正在回滚");
            if (!Directory.Exists(target) && Directory.Exists(backup))
            {
                moveDirectory(backup, target);
            }

            throw;
        }

        MigrateLegacyCliDirectory(target, backup, moveDirectory, log);
        CleanupOldBackups(parent, name, backup, log);
        TryCleanStaging(staged, log);

        string? relaunchError = null;
        var targetApplicationPath = Path.Combine(target, "PrinterShareFixer.exe");
        if (relaunch)
        {
            log($"重新启动程序：{targetApplicationPath}");
            try
            {
                string? startError = null;
                var started = startApplication is null
                    ? TryStartApplication(targetApplicationPath, target, out startError)
                    : startApplication(targetApplicationPath);

                if (!started)
                {
                    relaunchError = startError ?? "系统未返回新进程。";
                    log($"自动重启失败：{relaunchError}");
                }
            }
            catch (Exception ex)
            {
                relaunchError = ex.Message;
                log($"自动重启失败：{ex}");
            }
        }

        return new UpdateDirectoryResult(backup, targetApplicationPath, relaunchError);
    }

    private static void EnsureProductFiles(string directory, string label)
    {
        string[] requiredFiles =
        [
            "PrinterShareFixer.exe",
            "PrinterShareFixer.dll",
            "PrinterShareFixer.runtimeconfig.json",
        ];

        foreach (var file in requiredFiles)
        {
            if (!File.Exists(Path.Combine(directory, file)))
            {
                throw new InvalidOperationException($"{label}缺少产品文件：{file}");
            }
        }
    }

    private static bool IsSameOrNested(string child, string parent) =>
        string.Equals(child, parent, StringComparison.OrdinalIgnoreCase) ||
        child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static void MigrateLegacyCliDirectory(
        string target,
        string backup,
        Action<string, string> moveDirectory,
        Action<string> log)
    {
        const string productPrefix = "PrinterShareFixer-";
        var parent = Path.GetDirectoryName(target);
        var targetName = Path.GetFileName(target);
        if (parent is null || !targetName.StartsWith(productPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var legacyName = "psfix-cli-" + targetName[productPrefix.Length..];
        var legacyDirectory = Path.Combine(parent, legacyName);
        if (!Directory.Exists(legacyDirectory))
        {
            return;
        }

        var destination = Path.Combine(backup, "legacy-psfix-cli");
        try
        {
            moveDirectory(legacyDirectory, destination);
            log($"已把旧版命令行目录移入更新备份：{destination}");
        }
        catch (Exception ex)
        {
            log($"旧版命令行目录迁移失败（可手动删除 {legacyDirectory}）：{ex.Message}");
        }
    }

    private static void WaitForExit(int processId, TimeSpan timeout, Action<string> log)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            log($"等待主程序退出（PID {processId}）…");
            if (!process.WaitForExit((int)timeout.TotalMilliseconds))
            {
                log("等待超时，继续执行更新（主程序可能仍在运行，文件占用会导致失败）。");
            }
            else
            {
                log("主程序已退出。");
                // 让系统再释放一下文件句柄
                Thread.Sleep(800);
            }
        }
        catch (ArgumentException)
        {
            log("主程序已经不在运行。");
        }
        catch (Exception ex)
        {
            log($"等待主程序退出时出错：{ex.Message}");
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static void CleanupOldBackups(string parent, string name, string currentBackup, Action<string> log)
    {
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(parent, $"{name}.old-*"))
            {
                if (string.Equals(directory, currentBackup, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    Directory.Delete(directory, recursive: true);
                    log($"已清理旧备份 {directory}");
                }
                catch (Exception ex)
                {
                    log($"清理旧备份失败 {directory}：{ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            log($"枚举旧备份失败：{ex.Message}");
        }
    }

    private static void TryCleanStaging(string staged, Action<string> log)
    {
        try
        {
            // 更新程序自己就在这个目录里运行，删不掉是正常的（重启后由系统清理临时目录）
            var root = Directory.GetParent(staged)?.Parent?.FullName;
            if (root is not null && root.Contains("PrinterShareFixer-update", StringComparison.OrdinalIgnoreCase))
            {
                Directory.Delete(root, recursive: true);
                log($"已清理临时目录 {root}");
            }
        }
        catch (Exception ex)
        {
            log($"清理临时目录失败（可忽略）：{ex.Message}");
        }
    }

    private static void ShowMessage(string message, bool error)
    {
        if (string.Equals(
                Environment.GetEnvironmentVariable("PSF_TEST_SUPPRESS_UPDATE_DIALOGS"),
                "1",
                StringComparison.Ordinal))
        {
            return;
        }

        const uint MB_ICONERROR = 0x00000010;
        const uint MB_ICONINFORMATION = 0x00000040;
        try
        {
            MessageBoxW(IntPtr.Zero, message, "打印机共享修复工具 - 更新", error ? MB_ICONERROR : MB_ICONINFORMATION);
        }
        catch
        {
            // 弹不出提示就算了，日志里已经有记录
        }
    }

    private static bool TryStartApplication(string executablePath, string workingDirectory, out string? error)
    {
        const uint SEM_FAILCRITICALERRORS = 0x0001;
        const uint SEM_NOOPENFILEERRORBOX = 0x8000;

        error = null;
        var previousErrorMode = SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOOPENFILEERRORBOX);
        try
        {
            var startupInfo = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>() };
            var commandLine = new StringBuilder($"\"{executablePath}\"");
            if (CreateProcessW(
                    executablePath,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    inheritHandles: false,
                    creationFlags: 0,
                    environment: IntPtr.Zero,
                    workingDirectory,
                    ref startupInfo,
                    out var processInformation))
            {
                CloseHandle(processInformation.hThread);
                CloseHandle(processInformation.hProcess);
                return true;
            }

            error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
            return false;
        }
        finally
        {
            SetErrorMode(previousErrorMode);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcessW(
        string applicationName,
        StringBuilder commandLine,
        IntPtr processAttributes,
        IntPtr threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint creationFlags,
        IntPtr environment,
        string? currentDirectory,
        ref STARTUPINFO startupInfo,
        out PROCESS_INFORMATION processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll")]
    private static extern uint SetErrorMode(uint mode);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }
}
