using System.Text;

namespace PrinterShareFixer.Core.Update;

public enum UpdateMessageSurface
{
    Gui,
    Cli,
}

/// <summary>自动更新失败时的用户提示；手动 GitHub 下载始终保留。</summary>
public static class UpdateDeliveryMessages
{
    public static string FormatDownloadFailure(
        Exception exception,
        string releasesPageUrl,
        UpdateMessageSurface surface)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var manualUrl = UpdateUrlSanitizer.SanitizeForDisplay(releasesPageUrl);
        var lines = new StringBuilder()
            .AppendLine("自动更新暂时不可用。软件仍可继续使用，请打开下载页手动下载最新 ZIP。")
            .AppendLine($"手动下载：{manualUrl}");

        if (exception is UpdateDownloadException downloadException && downloadException.Attempts.Count > 0)
        {
            lines.AppendLine("GitHub 自动下载未完成：");
            foreach (var attempt in downloadException.Attempts.Take(5))
            {
                lines.AppendLine(
                    $"  {attempt.AttemptNumber}. {attempt.FailureCategory}（{attempt.State}，{attempt.Elapsed.TotalMilliseconds:F0} ms）{attempt.SanitizedUrl}");
            }
        }
        else
        {
            var category = exception is UpdateDownloadException downloadFailure
                ? downloadFailure.FailureCategory
                : exception.GetType().Name;
            lines.AppendLine($"自动更新路径没有返回可验证的更新包（{category}）。");
        }

        return surface == UpdateMessageSurface.Cli
            ? lines.ToString().TrimEnd()
            : lines.ToString().TrimEnd().Replace(Environment.NewLine, " ", StringComparison.Ordinal);
    }

    public static string CanonicalManualDownloadUrl(string repository) =>
        $"https://github.com/{repository}/releases/latest";
}
