namespace PrinterShareFixer.Core.Update;

/// <summary>生成 GUI 和普通 CLI 共用的更新进度文本。</summary>
public static class UpdateProgressFormatter
{
    public static string Format(UpdateDownloadProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var parts = new List<string> { progress.Stage };
        if (progress.Provider is { } provider)
        {
            parts.Add($"平台：{GetProviderName(provider)}");
        }

        if (!string.IsNullOrWhiteSpace(progress.SelectionReason))
        {
            parts.Add($"选择：{progress.SelectionReason}");
        }

        if (progress.ProbeLatency is { } latency)
        {
            parts.Add($"探测：{latency.TotalMilliseconds:F0} ms");
        }

        if (!string.IsNullOrWhiteSpace(progress.FailureCategory))
        {
            parts.Add($"失败类别：{progress.FailureCategory}");
        }

        if (!string.IsNullOrWhiteSpace(progress.IntegrityResult))
        {
            parts.Add($"完整性：{progress.IntegrityResult}");
        }

        var text = string.Join("；", parts);
        if (progress.Percent is not null)
        {
            text += $"；{progress.Percent.Value:F0}%（{progress.BytesReceived / 1024d / 1024:F1} MB）";
        }

        return text;
    }

    private static string GetProviderName(UpdateTransportProvider provider) => provider switch
    {
        UpdateTransportProvider.GitHub => "GitHub",
        UpdateTransportProvider.Gitee => "Gitee",
        _ => provider.ToString(),
    };
}
