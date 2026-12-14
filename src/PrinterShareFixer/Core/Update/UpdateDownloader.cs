using System.Net.Http;
using System.Security.Cryptography;

namespace PrinterShareFixer.Core.Update;

/// <summary>下载更新包、校验 SHA-256 并解压到临时目录。</summary>
public static class UpdateDownloader
{
    private static readonly HttpClient Client = CreateClient();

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
        ArgumentNullException.ThrowIfNull(release);
        return await DownloadAndStageAsync(
            release,
            currentIsSelfContained,
            Client,
            options: null,
            progress,
            attemptObserver: null,
            giteeApiUri: null,
            cancellationToken).ConfigureAwait(false);
    }

    internal static Task<StagedUpdate> DownloadAndStageAsync(
        UpdateRelease release,
        bool currentIsSelfContained,
        IProgress<UpdateDownloadProgress>? progress,
        CancellationToken cancellationToken,
        Action<UpdateDownloadAttempt>? attemptObserver) =>
        DownloadAndStageAsync(
            release,
            currentIsSelfContained,
            Client,
            options: null,
            progress,
            attemptObserver,
            giteeApiUri: null,
            cancellationToken);

    internal static async Task<StagedUpdate> DownloadAndStageAsync(
        UpdateRelease release,
        bool currentIsSelfContained,
        HttpClient client,
        UpdateDownloadOptions? options,
        IProgress<UpdateDownloadProgress>? progress,
        Action<UpdateDownloadAttempt>? attemptObserver,
        Uri? giteeApiUri,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(client);
        options ??= new UpdateDownloadOptions();

        var asset = release.FindPackage(currentIsSelfContained)
            ?? throw new InvalidOperationException("该版本没有找到可用的 zip 更新包。");
        if (asset.GiteeTransport is null)
        {
            var exactTagApiUri = giteeApiUri ?? GiteeReleaseLocator.ExactTagUri(release.TagName);
            var giteeTransport = await GiteeReleaseLocator.LocateAsync(
                client,
                release,
                asset,
                exactTagApiUri,
                options.GiteeLookupTimeout,
                cancellationToken).ConfigureAwait(false);
            if (giteeTransport is not null)
            {
                var routedAsset = asset with { GiteeTransport = giteeTransport };
                var routedAssets = release.Assets
                    .Select(candidate => ReferenceEquals(candidate, asset)
                        || string.Equals(candidate.Name, asset.Name, StringComparison.Ordinal)
                            ? routedAsset
                            : candidate)
                    .ToArray();
                release = release with { Assets = routedAssets };
            }
        }

        return await GitHubUpdateDownloader.DownloadAndStageAsync(
            release,
            currentIsSelfContained,
            client,
            options,
            progress,
            attemptObserver,
            cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"PrinterShareFixer/{AppInfo.Version}");
        return client;
    }

}
