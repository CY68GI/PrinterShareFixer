using PrinterShareFixer.Cli;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer;

/// <summary>统一进程入口：更新模式优先，其次 CLI，无参数时启动 WinUI。</summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        return ApplicationLauncher.Run(
            args,
            request => UpdateApplier.Apply(request),
            RunCli,
            WinUiHost.Run);
    }

    private static int RunCli(string[] args)
    {
        try
        {
            using var console = WindowsConsoleSession.Enter();
            return CliHost.RunAsync(args, console.CancellationToken).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            try
            {
                Console.Error.WriteLine($"CLI 初始化或执行失败：{ex.Message}");
            }
            catch
            {
                // No console is available; the non-zero exit code remains the signal.
            }

            return 1;
        }
    }
}
