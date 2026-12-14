using System.Net.Http;
using System.Text.Json;

namespace PrinterShareFixer.Core.Update;

/// <summary>Locates a Gitee attachment by exact release tag and exact asset filename.</summary>
internal static class GiteeReleaseLocator
{
    internal const string Repository = "CY68EWZRY/PrinterShareFixer";
    internal const string DefaultRepository = Repository;
    internal const string RepositoryPageUrl = $"https://gitee.com/{Repository}";
    internal const string ReleasesPageUrl = $"{RepositoryPageUrl}/releases";

    internal static Task<UpdateTransport?> LocateAsync(
        HttpClient client,
        UpdateRelease release,
        UpdateAsset asset,
        CancellationToken cancellationToken = default) =>
        LocateAsync(
            client,
            release,
            asset,
            ExactTagUri(release.TagName),
            TimeSpan.FromSeconds(5),
            cancellationToken);

    internal static async Task<UpdateTransport?> LocateAsync(
        HttpClient client,
        UpdateRelease release,
        UpdateAsset asset,
        Uri exactTagApiUri,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(exactTagApiUri);
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        using var boundedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        boundedCancellation.CancelAfter(timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, exactTagApiUri);
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                boundedCancellation.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(boundedCancellation.Token).ConfigureAwait(false);
            return Parse(json, release.TagName, asset.Name);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException)
        {
            return null;
        }
    }

    internal static UpdateTransport? Parse(string? json, string expectedTag, string expectedAssetName)
    {
        if (string.IsNullOrWhiteSpace(json)
            || string.IsNullOrWhiteSpace(expectedTag)
            || string.IsNullOrWhiteSpace(expectedAssetName))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("tag_name", out var tagElement)
                || tagElement.ValueKind != JsonValueKind.String
                || !string.Equals(tagElement.GetString(), expectedTag, StringComparison.Ordinal)
                || !root.TryGetProperty("assets", out var assetsElement)
                || assetsElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            UpdateTransport? match = null;
            foreach (var assetElement in assetsElement.EnumerateArray())
            {
                if (assetElement.ValueKind != JsonValueKind.Object
                    || !assetElement.TryGetProperty("name", out var nameElement)
                    || nameElement.ValueKind != JsonValueKind.String
                    || !string.Equals(nameElement.GetString(), expectedAssetName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (match is not null
                    || !assetElement.TryGetProperty("browser_download_url", out var urlElement)
                    || urlElement.ValueKind != JsonValueKind.String
                    || !UpdateTransportPolicy.TryCreateGiteeTransport(
                        urlElement.GetString(),
                        Repository,
                        expectedAssetName,
                        out var candidate))
                {
                    return null;
                }

                match = candidate;
            }

            return match;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static Uri ExactTagUri(string tagName)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            throw new ArgumentException("Release tag must not be empty.", nameof(tagName));
        }

        return new Uri(
            $"https://gitee.com/api/v5/repos/{Repository}/releases/tags/{Uri.EscapeDataString(tagName)}");
    }
}
