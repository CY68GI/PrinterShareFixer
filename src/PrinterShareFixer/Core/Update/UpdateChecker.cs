using System.Net.Http;
using System.Text.Json;
using PrinterShareFixer.Core.Runtime;

namespace PrinterShareFixer.Core.Update;

/// <summary>从 GitHub Releases API 检查是否有新版本。</summary>
public static class UpdateChecker
{
    public const string DefaultRepository = "CY68GI/PrinterShareFixer";

    private static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);
    private static readonly HttpClient Client = CreateClient();

    public const string Repository = DefaultRepository;

    public static bool IsSelfContainedInstall =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "coreclr.dll"));

    public static string CurrentVersionText => AppInfo.Version;

    public static string ReleasesPageUrl => $"https://github.com/{Repository}/releases/latest";

    public static string GiteeReleasesPageUrl => GiteeReleaseLocator.ReleasesPageUrl;

    public static Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default) =>
        CheckAsync(Client, DateTimeOffset.Now, cancellationToken);

    internal static async Task<UpdateCheckResult> CheckAsync(
        HttpClient client,
        DateTimeOffset now,
        CancellationToken cancellationToken = default,
        Uri? githubApiUri = null)
    {
        var url = (githubApiUri ?? new Uri($"https://api.github.com/repos/{Repository}/releases/latest")).AbsoluteUri;
        string failure;
        try
        {
            using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                failure = $"GitHub 返回 {(int)response.StatusCode} {response.ReasonPhrase}";
            }
            else
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var release = GitHubReleaseMetadataConverter.Convert(json, Repository);
                if (release is not null)
                {
                    return RememberSuccessfulCheck(CreateCheckResult(release));
                }

                failure = "GitHub 返回内容无法解析、缺少可信 SHA-256 或不属于当前仓库";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            failure = "GitHub API 请求超时";
        }
        catch (Exception exception)
        {
            failure = $"GitHub API 不可用（{exception.GetType().Name}）";
        }

        return UpdateCheckResult.Failed(
            $"查询更新失败：{failure}。可手动下载：GitHub {ReleasesPageUrl}；Gitee {GiteeReleasesPageUrl}");
    }

    public static string GiteeReleasePageUrl(string? tagName) =>
        string.IsNullOrWhiteSpace(tagName)
            ? GiteeReleasesPageUrl
            : $"{GiteeReleasesPageUrl}/tag/{Uri.EscapeDataString(tagName)}";

    private static UpdateCheckResult CreateCheckResult(UpdateRelease release)
    {
        var current = ParseVersion(AppInfo.Version);
        return current is not null && release.Version <= current
            ? new UpdateCheckResult(UpdateCheckStatus.UpToDate, release, $"已是最新版本（v{AppInfo.Version}）。")
            : new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, release, $"发现新版本 v{release.Version}。");
    }

    private static UpdateCheckResult RememberSuccessfulCheck(UpdateCheckResult result)
    {
        RememberCheck(result);
        return result;
    }

    public static bool ShouldAutoCheck()
    {
        var state = LoadState();
        return state.LastCheck is null || DateTimeOffset.Now - state.LastCheck.Value >= AutoCheckInterval;
    }

    public static string? LastKnownNewerVersion()
    {
        var state = LoadState();
        var current = ParseVersion(AppInfo.Version);
        var latest = ParseVersion(state.LatestVersion);
        return current is not null && latest is not null && latest > current
            ? state.LatestVersion
            : null;
    }

    public static void RememberCheck(UpdateCheckResult result)
    {
        try
        {
            var state = new UpdateState
            {
                LastCheck = DateTimeOffset.Now,
                LatestVersion = result.Release?.Version.ToString() ?? string.Empty,
            };

            Directory.CreateDirectory(AppPaths.Root);
            File.WriteAllText(
                StatePath,
                JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // 缓存失败不影响更新流程
        }
    }

    private static string StatePath => Path.Combine(AppPaths.Root, "update-state.json");

    private static UpdateState LoadState()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                var state = JsonSerializer.Deserialize<UpdateState>(File.ReadAllText(StatePath));
                if (state is not null)
                {
                    return state;
                }
            }
        }
        catch
        {
            // 读不出来就当没检查过
        }

        return new UpdateState();
    }

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"PrinterShareFixer/{AppInfo.Version}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    internal static Version? ParseVersion(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var cleaned = text.Trim().TrimStart('v', 'V');
        var dash = cleaned.IndexOf('-');
        if (dash > 0)
        {
            return null;
        }

        return Version.TryParse(cleaned, out var version) ? version : null;
    }

    private sealed class UpdateState
    {
        public DateTimeOffset? LastCheck { get; set; }

        public string LatestVersion { get; set; } = string.Empty;
    }
}
