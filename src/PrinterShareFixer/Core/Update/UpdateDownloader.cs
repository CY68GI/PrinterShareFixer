using System.Security.Cryptography;

namespace PrinterShareFixer.Core.Update;

/// <summary>下载更新包、校验 SHA-256 并解压到临时目录。</summary>
public static class UpdateDownloader
{
    internal static string StagingRootDirectory =>
        Path.Combine(Path.GetTempPath(), "PrinterShareFixer-update");

    public static string StagingRoot(Version version) =>
        Path.Combine(StagingRootDirectory, version.ToString());

    public static async Task<StagedUpdate> DownloadAndStageAsync(
        UpdateRelease release,
        bool currentIsSelfContained,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return await GitHubUpdateDownloader.DownloadAndStageAsync(
            release,
            currentIsSelfContained,
            progress,
            cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

}
