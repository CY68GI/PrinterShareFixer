using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateProgressFormatterTests
{
    [Fact]
    public void Format_IncludesStageFailureCategoryIntegrityAndPercent()
    {
        var progress = new UpdateDownloadProgress("正在校验更新包", 10, 100)
        {
            FailureCategory = "Http",
            IntegrityResult = "SHA-256",
        };

        var text = UpdateProgressFormatter.Format(progress);

        Assert.Contains("正在校验更新包", text, StringComparison.Ordinal);
        Assert.Contains("失败类别：Http", text, StringComparison.Ordinal);
        Assert.Contains("完整性：SHA-256", text, StringComparison.Ordinal);
        Assert.Contains("10%", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_DoesNotEmitRawUrlOrQuerySecrets()
    {
        var progress = new UpdateDownloadProgress("正在下载更新包", 0, 100)
        {
            FailureCategory = "Network",
        };

        var text = UpdateProgressFormatter.Format(progress);

        Assert.DoesNotContain("https://", text, StringComparison.Ordinal);
        Assert.DoesNotContain("token=", text, StringComparison.Ordinal);
        Assert.DoesNotContain("signature=", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_IncludesProviderProbeSelectionAndIntegrityDiagnostics()
    {
        var progress = new UpdateDownloadProgress("下载完成", 100, 100)
        {
            Provider = UpdateTransportProvider.Gitee,
            ProbeLatency = TimeSpan.FromMilliseconds(23.4),
            SelectionReason = "探测延迟最低",
            IntegrityResult = "SHA-256",
        };

        var text = UpdateProgressFormatter.Format(progress);

        Assert.Contains("平台：Gitee", text, StringComparison.Ordinal);
        Assert.Contains("探测：23 ms", text, StringComparison.Ordinal);
        Assert.Contains("选择：探测延迟最低", text, StringComparison.Ordinal);
        Assert.Contains("完整性：SHA-256", text, StringComparison.Ordinal);
    }
}
