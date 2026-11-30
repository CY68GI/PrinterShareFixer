using System.Diagnostics;

namespace PrinterShareFixer.Tests;

public sealed class GuiProcessTests
{
    [Fact]
    public async Task NoArguments_StartsGuiWindow()
    {
        var executablePath = FindProductExecutable();
        var productDirectory = Path.GetDirectoryName(executablePath)!;

        using var process = Process.Start(new ProcessStartInfo(executablePath)
        {
            UseShellExecute = false,
            WorkingDirectory = productDirectory,
        }) ?? throw new InvalidOperationException("Unable to start GUI process.");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            while (!timeout.IsCancellationRequested && !process.HasExited)
            {
                process.Refresh();
                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    break;
                }

                await Task.Delay(100, timeout.Token);
            }

            process.Refresh();
            if (process.HasExited)
            {
                Assert.Fail($"GUI process exited with code {process.ExitCode}.");
            }

            Assert.NotEqual(IntPtr.Zero, process.MainWindowHandle);
            Assert.Contains("打印机共享修复工具", process.MainWindowTitle);
        }
        finally
        {
            if (!process.HasExited)
            {
                _ = process.CloseMainWindow();
                if (!process.WaitForExit(5000))
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit();
                }
            }
        }
    }

    private static string FindProductExecutable()
    {
        var repositoryRoot = FindRepositoryRoot();
        var configuration = AppContext.BaseDirectory.Contains(
            $"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}",
            StringComparison.OrdinalIgnoreCase)
            ? "Release"
            : "Debug";
        const string targetFramework = "net10.0-windows10.0.19041.0";
        var candidates = new[]
        {
            Path.Combine(repositoryRoot, "build", "bin", "PrinterShareFixer", configuration, targetFramework, "win-x64", "PrinterShareFixer.exe"),
            Path.Combine(repositoryRoot, "build", "bin", "PrinterShareFixer", "x64", configuration, targetFramework, "win-x64", "PrinterShareFixer.exe"),
        };

        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException($"Missing product executable. Checked: {string.Join(", ", candidates)}");
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PrinterShareFixer.sln")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Unable to locate the repository root.");
    }
}
