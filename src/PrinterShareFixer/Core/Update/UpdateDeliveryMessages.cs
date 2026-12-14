using System.Text;

namespace PrinterShareFixer.Core.Update;

public enum UpdateMessageSurface
{
    Gui,
    Cli,
}

/// <summary>自动更新失败时的用户提示；手动 GitHub 和 Gitee 下载始终保留。</summary>
public static class UpdateDeliveryMessages
{
    public static string FormatDownloadFailure(
        Exception exception,
        string releasesPageUrl,
        UpdateMessageSurface surface) =>
        FormatDownloadFailure(
            exception,
            releasesPageUrl,
            UpdateChecker.GiteeReleasesPageUrl,
            surface);

    public static string FormatDownloadFailure(
        Exception exception,
        string githubReleasesPageUrl,
        string giteeReleasesPageUrl,
        UpdateMessageSurface surface)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var githubUrl = UpdateUrlSanitizer.SanitizeForDisplay(githubReleasesPageUrl);
        var giteeUrl = UpdateUrlSanitizer.SanitizeForDisplay(giteeReleasesPageUrl);
        var lines = new StringBuilder()
            .AppendLine("自动更新暂时不可用。软件仍可继续使用，请打开下载页手动下载最新 ZIP。")
            .AppendLine($"GitHub 手动下载：{githubUrl}")
            .AppendLine($"Gitee 手动下载：{giteeUrl}");

        if (exception is UpdateDownloadException downloadException && downloadException.Attempts.Count > 0)
        {
            lines.AppendLine("自动下载未完成：");
            foreach (var attempt in downloadException.Attempts.Take(5))
            {
                var safeAttemptUrl = UpdateUrlSanitizer.SanitizeForDisplay(attempt.SanitizedUrl);
                lines.AppendLine(
                    $"  {attempt.AttemptNumber}. {attempt.Provider} {attempt.FailureCategory}（{attempt.State}，{attempt.Elapsed.TotalMilliseconds:F0} ms）{safeAttemptUrl}");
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
