using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateDeliveryMessagesTests
{
    private const string ReleasesUrl = "https://github.com/CY68GI/PrinterShareFixer/releases/latest";

    [Fact]
    public void FormatDownloadFailure_GuiAndCliShowCanonicalManualDownloadPath()
    {
        var exception = new UpdateDownloadException("all failed", []);

        var gui = UpdateDeliveryMessages.FormatDownloadFailure(
            exception,
            ReleasesUrl,
            UpdateMessageSurface.Gui);
        var cli = UpdateDeliveryMessages.FormatDownloadFailure(
            exception,
            ReleasesUrl,
            UpdateMessageSurface.Cli);

        Assert.Contains(ReleasesUrl, gui, StringComparison.Ordinal);
        Assert.Contains(ReleasesUrl, cli, StringComparison.Ordinal);
        Assert.Contains("手动下载", gui, StringComparison.Ordinal);
        Assert.Contains("软件仍可继续使用", cli, StringComparison.Ordinal);
        Assert.DoesNotContain("损坏", gui, StringComparison.Ordinal);
        Assert.DoesNotContain("已损坏", cli, StringComparison.Ordinal);
        Assert.DoesNotContain(Environment.NewLine, gui, StringComparison.Ordinal);
        Assert.Contains(Environment.NewLine, cli, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatDownloadFailure_IncludesGitHubAttemptCategoryAndUrl()
    {
        var exception = new UpdateDownloadException(
            "all failed",
            [
                new UpdateDownloadAttempt(
                    1,
                    "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/package.zip",
                    UpdateDownloadAttemptState.HttpError,
                    503,
                    0,
                    TimeSpan.FromMilliseconds(125),
                    "Http",
                    "server error"),
            ]);

        var message = UpdateDeliveryMessages.FormatDownloadFailure(
            exception,
            ReleasesUrl,
            UpdateMessageSurface.Cli);

        Assert.Contains("GitHub", message, StringComparison.Ordinal);
        Assert.Contains("Http", message, StringComparison.Ordinal);
        Assert.Contains("125 ms", message, StringComparison.Ordinal);
        Assert.Contains("/releases/download/v1.7.0/package.zip", message, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatDownloadFailure_ShowsBothManualReleasePagesAndProviderAttempts()
    {
        var giteeUrl = UpdateChecker.GiteeReleasesPageUrl;
        var exception = new UpdateDownloadException(
            "all failed",
            [
                new UpdateDownloadAttempt(
                    1,
                    "https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/42/download/package.zip",
                    UpdateDownloadAttemptState.HttpError,
                    503,
                    0,
                    TimeSpan.FromMilliseconds(80),
                    "Http",
                    "server error")
                {
                    Provider = UpdateTransportProvider.Gitee,
                },
                new UpdateDownloadAttempt(
                    2,
                    "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/package.zip",
                    UpdateDownloadAttemptState.HttpError,
                    503,
                    0,
                    TimeSpan.FromMilliseconds(90),
                    "Http",
                    "server error"),
            ]);

        var message = UpdateDeliveryMessages.FormatDownloadFailure(
            exception,
            ReleasesUrl,
            giteeUrl,
            UpdateMessageSurface.Cli);

        Assert.Contains(ReleasesUrl, message, StringComparison.Ordinal);
        Assert.Contains(giteeUrl, message, StringComparison.Ordinal);
        Assert.Contains("1. Gitee", message, StringComparison.Ordinal);
        Assert.Contains("2. GitHub", message, StringComparison.Ordinal);
    }
}
