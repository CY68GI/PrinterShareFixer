using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;

namespace PrinterShareFixer.Core.Update;

public sealed record UpdateDownloadOptions
{
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromMinutes(10);
    public string? StagingRootDirectory { get; init; }
    public long MaximumDownloadBytes { get; init; } = 2L * 1024 * 1024 * 1024;
    public long MaximumExtractedBytes { get; init; } = 2L * 1024 * 1024 * 1024;
    public int MaximumExtractedFiles { get; init; } = 20_000;
}

public enum UpdateDownloadAttemptState
{
    Succeeded,
    HttpError,
    Timeout,
    NetworkError,
    IntegrityFailure,
}

public sealed record UpdateDownloadAttempt(
    int AttemptNumber,
    string SanitizedUrl,
    UpdateDownloadAttemptState State,
    int? StatusCode,
    long BytesReceived,
    TimeSpan Elapsed,
    string FailureCategory,
    string Message)
{
    public bool Succeeded => State == UpdateDownloadAttemptState.Succeeded;
}

public sealed class UpdateDownloadException : Exception
{
    public UpdateDownloadException(
        string message,
        IReadOnlyList<UpdateDownloadAttempt> attempts,
        string failureCategory = "DownloadFailed")
        : base(message)
    {
        Attempts = attempts;
        FailureCategory = failureCategory;
    }

    public IReadOnlyList<UpdateDownloadAttempt> Attempts { get; }

    public string FailureCategory { get; }
}

public static class UpdateIntegrityFailureCategories
{
    public const string TrustedHashMissing = "TrustedHashMissing";
    public const string TrustedHashMalformed = "TrustedHashMalformed";
    public const string TrustedHashTruncated = "TrustedHashTruncated";
    public const string Sha256Mismatch = "Sha256Mismatch";
    public const string AssetTooLarge = "AssetTooLarge";
    public const string DownloadTooLarge = "DownloadTooLarge";
    public const string ExtractedSizeExceeded = "ExtractedSizeExceeded";
    public const string ExtractedFileCountExceeded = "ExtractedFileCountExceeded";
    public const string UnsafeArchivePath = "UnsafeArchivePath";
    public const string DuplicateArchivePath = "DuplicateArchivePath";
    public const string InvalidRedirect = "InvalidRedirect";
}

public sealed class UpdatePackageValidationException(string message, string failureCategory) : Exception(message)
{
    public string FailureCategory { get; } = failureCategory;
}

/// <summary>Downloads the canonical GitHub asset once and stages it after mandatory SHA-256 validation.</summary>
public static class GitHubUpdateDownloader
{
    private static readonly HttpClient Client = CreateClient();

    internal static Task<StagedUpdate> DownloadAndStageAsync(
        UpdateRelease release,
        bool currentIsSelfContained,
        IProgress<UpdateDownloadProgress>? progress,
        CancellationToken cancellationToken,
        Action<UpdateDownloadAttempt>? attemptObserver = null) =>
        DownloadAndStageAsync(
            release,
            currentIsSelfContained,
            Client,
            options: null,
            progress,
            attemptObserver,
            cancellationToken);

    internal static async Task<StagedUpdate> DownloadAndStageAsync(
        UpdateRelease release,
        bool currentIsSelfContained,
        HttpClient client,
        UpdateDownloadOptions? options = null,
        IProgress<UpdateDownloadProgress>? progress = null,
        Action<UpdateDownloadAttempt>? attemptObserver = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(client);

        options ??= new UpdateDownloadOptions();
        ValidateOptions(options);

        var asset = release.FindPackage(currentIsSelfContained)
            ?? throw new InvalidOperationException("该版本没有找到可用的 zip 更新包。");
        if (string.IsNullOrWhiteSpace(asset.Name)
            || Path.GetFileName(asset.Name) != asset.Name
            || !asset.IsPackage)
        {
            throw new UpdateDownloadException(
                "GitHub Release 资产名称无效。",
                [],
                "InvalidAssetName");
        }

        var trustedHashFailure = ValidateTrustedSha256(asset.Sha256);
        if (trustedHashFailure is not null)
        {
            throw new UpdateDownloadException(
                "GitHub 元数据没有提供有效的 SHA-256，已拒绝下载。",
                [],
                trustedHashFailure);
        }

        if (!TryGetCanonicalGitHubAssetUri(asset.DownloadUrl, out var packageUri))
        {
            throw new UpdateDownloadException("GitHub Release 资产地址无效。", [], "InvalidUrl");
        }

        var attempt = await DownloadOneAsync(
            client,
            packageUri,
            release.Version,
            asset,
            options,
            progress,
            cancellationToken).ConfigureAwait(false);
        attemptObserver?.Invoke(attempt);
        if (!attempt.Succeeded)
        {
            throw new UpdateDownloadException(attempt.Message, [attempt], attempt.FailureCategory);
        }

        var zipPath = Path.Combine(GetVersionDirectory(release.Version, options), asset.Name);
        StagedUpdate staged;
        try
        {
            staged = await StagePackage(release.Version, asset, zipPath, options, progress, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (UpdatePackageValidationException exception)
        {
            try
            {
                Directory.Delete(Path.GetDirectoryName(zipPath)!, recursive: true);
            }
            catch
            {
                // Failed staging cleanup is best effort.
            }

            throw new UpdateDownloadException(exception.Message, [attempt], exception.FailureCategory);
        }

        progress?.Report(new UpdateDownloadProgress("完整性校验通过：SHA-256", 0, null)
        {
            IntegrityResult = "SHA-256",
        });
        return staged;
    }

    internal static async Task<UpdateDownloadAttempt> DownloadOneAsync(
        HttpClient client,
        Uri packageUri,
        Version version,
        UpdateAsset asset,
        UpdateDownloadOptions options,
        IProgress<UpdateDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        var safeUrl = UpdateUrlSanitizer.SanitizeForDisplay(packageUri.AbsoluteUri);
        var versionDirectory = GetVersionDirectory(version, options);
        Directory.CreateDirectory(versionDirectory);
        var partialPath = Path.Combine(versionDirectory, $"{asset.Name}.partial");
        TryDelete(partialPath);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.AttemptTimeout);
        var stopwatch = Stopwatch.StartNew();
        long received = 0;
        try
        {
            if (asset.SizeBytes > options.MaximumDownloadBytes)
            {
                return Failure(
                    UpdateDownloadAttemptState.IntegrityFailure,
                    UpdateIntegrityFailureCategories.AssetTooLarge,
                    "GitHub 元数据中的更新包大小超过允许上限。",
                    null);
            }

            progress?.Report(new UpdateDownloadProgress("正在连接 GitHub", 0, asset.SizeBytes > 0 ? asset.SizeBytes : null));
            using var response = await SendPackageRequestAsync(
                client,
                packageUri,
                timeout.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return Failure(
                    UpdateDownloadAttemptState.HttpError,
                    "Http",
                    $"GitHub 返回 {(int)response.StatusCode}。",
                    (int)response.StatusCode);
            }

            if (response.Content.Headers.ContentLength is > 0 and var declaredLength
                && declaredLength > options.MaximumDownloadBytes)
            {
                return Failure(
                    UpdateDownloadAttemptState.IntegrityFailure,
                    UpdateIntegrityFailureCategories.DownloadTooLarge,
                    "GitHub 声明的下载大小超过允许上限。",
                    (int)response.StatusCode);
            }

            var total = response.Content.Headers.ContentLength ?? (asset.SizeBytes > 0 ? asset.SizeBytes : null);
            var downloadProgress = new UpdateDownloadProgress("正在从 GitHub 下载", 0, total);
            progress?.Report(downloadProgress);
            await using (var source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false))
            await using (var target = File.Create(partialPath))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await source.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                {
                    if (received + read > options.MaximumDownloadBytes)
                    {
                        TryDelete(partialPath);
                        return Failure(
                            UpdateDownloadAttemptState.IntegrityFailure,
                            UpdateIntegrityFailureCategories.DownloadTooLarge,
                            "下载内容超过允许的大小上限。",
                            (int)response.StatusCode);
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
                    received += read;
                    progress?.Report(downloadProgress with { BytesReceived = received });
                }
            }

            progress?.Report(new UpdateDownloadProgress("正在校验 GitHub SHA-256", received, received));
            var actual = await ComputeSha256Async(partialPath, timeout.Token).ConfigureAwait(false);
            if (!string.Equals(actual, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                TryDelete(partialPath);
                return Failure(
                    UpdateDownloadAttemptState.IntegrityFailure,
                    UpdateIntegrityFailureCategories.Sha256Mismatch,
                    "更新包 SHA-256 校验失败，已删除下载文件。",
                    null);
            }

            var finalPath = Path.Combine(versionDirectory, asset.Name);
            File.Move(partialPath, finalPath, overwrite: true);
            return new UpdateDownloadAttempt(
                1,
                safeUrl,
                UpdateDownloadAttemptState.Succeeded,
                (int)response.StatusCode,
                received,
                stopwatch.Elapsed,
                "None",
                "从 GitHub 下载并完成 SHA-256 校验。");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TryDelete(partialPath);
            throw;
        }
        catch (OperationCanceledException)
        {
            TryDelete(partialPath);
            return Failure(UpdateDownloadAttemptState.Timeout, "Timeout", "GitHub 下载超时。", null);
        }
        catch (UpdatePackageValidationException exception)
            when (exception.FailureCategory == UpdateIntegrityFailureCategories.InvalidRedirect)
        {
            TryDelete(partialPath);
            return Failure(UpdateDownloadAttemptState.HttpError, exception.FailureCategory, exception.Message, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            TryDelete(partialPath);
            return Failure(UpdateDownloadAttemptState.NetworkError, "Network", "GitHub 下载网络中断。", null);
        }

        UpdateDownloadAttempt Failure(
            UpdateDownloadAttemptState state,
            string category,
            string message,
            int? statusCode)
        {
            progress?.Report(new UpdateDownloadProgress(message, received, null)
            {
                FailureCategory = category,
            });
            return new UpdateDownloadAttempt(
                1,
                safeUrl,
                state,
                statusCode,
                received,
                stopwatch.Elapsed,
                category,
                message);
        }
    }

    private static async Task<StagedUpdate> StagePackage(
        Version version,
        UpdateAsset asset,
        string zipPath,
        UpdateDownloadOptions options,
        IProgress<UpdateDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var folder = Path.GetDirectoryName(zipPath)!;
        progress?.Report(new UpdateDownloadProgress("正在解压更新包", 0, null));
        var extractRoot = Path.Combine(folder, "extracted");
        if (Directory.Exists(extractRoot))
        {
            Directory.Delete(extractRoot, recursive: true);
        }

        await ExtractArchiveSafely(zipPath, extractRoot, options, cancellationToken).ConfigureAwait(false);
        var appDirectory = FindAppDirectory(extractRoot)
            ?? throw new UpdatePackageValidationException(
                "更新包里没有找到 PrinterShareFixer.exe，可能下载到了错误的文件。",
                "MissingExecutable");
        foreach (var requiredFile in new[]
                 {
                     "PrinterShareFixer.exe",
                     "PrinterShareFixer.dll",
                     "PrinterShareFixer.runtimeconfig.json",
                 })
        {
            if (!File.Exists(Path.Combine(appDirectory, requiredFile)))
            {
                throw new UpdatePackageValidationException(
                    $"更新包产品目录缺少必要文件：{requiredFile}。",
                    "MissingProductFile");
            }
        }

        return new StagedUpdate(version.ToString(), zipPath, appDirectory, asset);
    }

    internal static async Task ExtractArchiveSafely(
        string zipPath,
        string extractRoot,
        UpdateDownloadOptions options,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(extractRoot);
        var normalizedRoot = Path.GetFullPath(extractRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var destinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            if (archive.Entries.Count > options.MaximumExtractedFiles)
            {
                throw new UpdatePackageValidationException(
                    "更新包解压后的文件数量超过允许上限。",
                    UpdateIntegrityFailureCategories.ExtractedFileCountExceeded);
            }

            long totalLength = 0;
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var destination = Path.GetFullPath(Path.Combine(normalizedRoot, entry.FullName));
                if (!destination.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UpdatePackageValidationException(
                        "更新包包含目录穿越路径。",
                        UpdateIntegrityFailureCategories.UnsafeArchivePath);
                }

                if (!destinations.Add(destination))
                {
                    throw new UpdatePackageValidationException(
                        "更新包包含重复路径。",
                        UpdateIntegrityFailureCategories.DuplicateArchivePath);
                }

                try
                {
                    totalLength = checked(totalLength + entry.Length);
                }
                catch (OverflowException)
                {
                    throw new UpdatePackageValidationException(
                        "更新包声明的解压大小无效。",
                        UpdateIntegrityFailureCategories.ExtractedSizeExceeded);
                }

                if (totalLength > options.MaximumExtractedBytes)
                {
                    throw new UpdatePackageValidationException(
                        "更新包解压后的总大小超过允许上限。",
                        UpdateIntegrityFailureCategories.ExtractedSizeExceeded);
                }
            }

            long writtenTotal = 0;
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var destination = Path.GetFullPath(Path.Combine(normalizedRoot, entry.FullName));
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal)
                    || entry.FullName.EndsWith("\\", StringComparison.Ordinal))
                {
                    Directory.CreateDirectory(destination);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var input = entry.Open();
                using var output = File.Create(destination);
                var buffer = new byte[81920];
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    writtenTotal += read;
                    if (writtenTotal > options.MaximumExtractedBytes)
                    {
                        throw new UpdatePackageValidationException(
                            "更新包实际解压大小超过允许上限。",
                            UpdateIntegrityFailureCategories.ExtractedSizeExceeded);
                    }

                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch
        {
            TryDeleteDirectory(extractRoot);
            throw;
        }
    }

    internal static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string? FindAppDirectory(string root) => Directory
        .EnumerateFiles(root, "PrinterShareFixer.exe", SearchOption.AllDirectories)
        .Select(Path.GetDirectoryName)
        .Where(directory => !string.IsNullOrEmpty(directory))
        .Cast<string>()
        .OrderByDescending(directory => Directory.GetFiles(directory, "*.dll").Length)
        .FirstOrDefault();

    private static string GetVersionDirectory(Version version, UpdateDownloadOptions options) =>
        Path.Combine(options.StagingRootDirectory ?? UpdateDownloader.StagingRootDirectory, version.ToString());

    private static bool TryGetCanonicalGitHubAssetUri(string value, out Uri uri)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var candidate)
            && candidate.Scheme == Uri.UriSchemeHttps
            && string.Equals(candidate.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            uri = candidate;
            return true;
        }

        uri = null!;
        return false;
    }

    private static async Task<HttpResponseMessage> SendPackageRequestAsync(
        HttpClient client,
        Uri packageUri,
        CancellationToken cancellationToken)
    {
        var currentUri = packageUri;
        const int maximumRedirects = 5;

        for (var redirectCount = 0; ; redirectCount++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);

            if (!IsRedirect(response.StatusCode))
            {
                return response;
            }

            var location = response.Headers.Location;
            if (location is null)
            {
                response.Dispose();
                throw new UpdatePackageValidationException(
                    "GitHub 资产请求返回了缺少目标地址的重定向。",
                    UpdateIntegrityFailureCategories.InvalidRedirect);
            }

            var nextUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
            if (!IsTrustedGitHubAssetUri(nextUri) || redirectCount >= maximumRedirects)
            {
                response.Dispose();
                throw new UpdatePackageValidationException(
                    "GitHub 资产请求被重定向到不受信任或过多的目标地址。",
                    UpdateIntegrityFailureCategories.InvalidRedirect);
            }

            response.Dispose();
            currentUri = nextUri;
        }
    }

    private static bool IsRedirect(System.Net.HttpStatusCode statusCode) => statusCode is
        System.Net.HttpStatusCode.MovedPermanently
        or System.Net.HttpStatusCode.Redirect
        or System.Net.HttpStatusCode.RedirectMethod
        or System.Net.HttpStatusCode.TemporaryRedirect
        or System.Net.HttpStatusCode.PermanentRedirect;

    private static bool IsTrustedGitHubAssetUri(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps
        && (string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Cleanup failure does not hide the download result.
        }
    }

    private static void TryDeleteDirectory(string? path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Cleanup failure is best effort.
        }
    }

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"PrinterShareFixer/{AppInfo.Version}");
        return client;
    }

    private static void ValidateOptions(UpdateDownloadOptions options)
    {
        if (options.AttemptTimeout <= TimeSpan.Zero
            || options.MaximumDownloadBytes <= 0
            || options.MaximumExtractedBytes <= 0
            || options.MaximumExtractedFiles <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "下载选项包含无效数值。");
        }
    }

    private static string? ValidateTrustedSha256(string? sha256)
    {
        if (string.IsNullOrWhiteSpace(sha256))
        {
            return UpdateIntegrityFailureCategories.TrustedHashMissing;
        }

        if (sha256.Length < 64 && sha256.All(Uri.IsHexDigit))
        {
            return UpdateIntegrityFailureCategories.TrustedHashTruncated;
        }

        if (sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
        {
            return UpdateIntegrityFailureCategories.TrustedHashMalformed;
        }

        return null;
    }
}
