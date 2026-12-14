using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;

namespace PrinterShareFixer.App;

internal static class ElevationService
{
    private const int ErrorCancelled = 1223;

    public static bool TryRestartElevated(out string error) =>
        TryRestartElevated(startInfo => Process.Start(startInfo), out error);

    internal static bool TryRestartElevated(
        Func<ProcessStartInfo, Process?> startProcess,
        out string error,
        bool? isElevated = null)
    {
        error = string.Empty;
        if (isElevated ?? AppState.Current.IsElevated)
        {
            error = "当前程序已经以管理员身份运行。";
            return false;
        }

        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            error = "无法确定当前程序路径，请手动右键选择“以管理员身份运行”。";
            return false;
        }

        try
        {
            var startInfo = new ProcessStartInfo(processPath)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory,
                WindowStyle = ProcessWindowStyle.Normal,
            };

            if (string.Equals(Path.GetFileName(processPath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                var assemblyPath = Assembly.GetEntryAssembly()?.Location;
                if (string.IsNullOrWhiteSpace(assemblyPath))
                {
                    error = "无法确定程序集路径，请手动右键选择“以管理员身份运行”。";
                    return false;
                }

                startInfo.ArgumentList.Add(assemblyPath);
            }

            _ = startProcess(startInfo) ?? throw new InvalidOperationException("无法启动管理员进程。");
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            error = "已取消管理员授权。当前窗口仍可继续查看状态和生成诊断报告。";
            return false;
        }
        catch (Exception ex)
        {
            error = $"无法以管理员身份重新启动：{ex.Message}";
            return false;
        }
    }
}
