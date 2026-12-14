using System.ComponentModel;
using System.Diagnostics;
using System.Xml.Linq;
using PrinterShareFixer.App;

namespace PrinterShareFixer.Tests;

public sealed class ElevationServiceTests
{
    [Fact]
    public void AcceptedPrompt_StartsRunAsProcess()
    {
        ProcessStartInfo? captured = null;
        using var current = Process.GetCurrentProcess();

        var started = ElevationService.TryRestartElevated(
            info =>
            {
                captured = info;
                return current;
            },
            out var error,
            isElevated: false);

        Assert.True(started);
        Assert.Equal(string.Empty, error);
        Assert.NotNull(captured);
        Assert.True(captured.UseShellExecute);
        Assert.Equal("runas", captured.Verb);
    }

    [Fact]
    public void CancelledPrompt_ReturnsFriendlyMessage()
    {
        var started = ElevationService.TryRestartElevated(
            _ => throw new Win32Exception(1223),
            out var error,
            isElevated: false);

        Assert.False(started);
        Assert.Contains("已取消管理员授权", error);
    }

    [Fact]
    public void ApplicationManifest_AllowsStandardUserCli()
    {
        var root = FindRepositoryRoot();
        var manifestPath = Path.Combine(root, "src", "PrinterShareFixer", "UI", "app.manifest");
        var document = XDocument.Load(manifestPath);
        var level = document
            .Descendants()
            .First(element => element.Name.LocalName == "requestedExecutionLevel")
            .Attribute("level")!
            .Value;

        Assert.Equal("asInvoker", level);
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
