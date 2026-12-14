using System.Text.Json;

namespace PrinterShareFixer.Core.Update;

/// <summary>将 GitHub Releases API 的响应转换为更新发行记录。</summary>
public static class GitHubReleaseMetadataConverter
{
    public static UpdateRelease? Convert(string json, string expectedRepository)
    {
        if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(expectedRepository))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (TryGetBoolean(root, "draft") || TryGetBoolean(root, "prerelease"))
            {
                return null;
            }

            var tag = GetString(root, "tag_name");
            var version = UpdateChecker.ParseVersion(tag);
            if (version is null)
            {
                return null;
            }

            var canonicalAssetPrefix = $"https://github.com/{expectedRepository}/releases/download/{tag}/";
            var assets = new List<UpdateAsset>();
            if (root.TryGetProperty("assets", out var assetsElement))
            {
                if (assetsElement.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }

                foreach (var assetElement in assetsElement.EnumerateArray())
                {
                    if (assetElement.ValueKind != JsonValueKind.Object)
                    {
                        return null;
                    }

                    var name = GetString(assetElement, "name");
                    var url = GetString(assetElement, "browser_download_url");
                    var size = assetElement.TryGetProperty("size", out var sizeElement)
                        && sizeElement.TryGetInt64(out var parsedSize)
                            ? parsedSize
                            : 0;

                    if (name.Length == 0
                        || Path.GetFileName(name) != name
                        || string.IsNullOrWhiteSpace(url)
                        || !url.StartsWith(canonicalAssetPrefix, StringComparison.Ordinal))
                    {
                        return null;
                    }

                    var sha256 = ParseDigest(assetElement, out var digestValid);
                    if (!digestValid)
                    {
                        return null;
                    }

                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                        && string.IsNullOrWhiteSpace(sha256))
                    {
                        return null;
                    }

                    assets.Add(new UpdateAsset(name, size, sha256, url));
                }
            }

            if (!assets.Any(asset => asset.IsPackage))
            {
                return null;
            }

            var canonicalReleasePrefix = $"https://github.com/{expectedRepository}/releases/";
            var htmlUrl = GetString(root, "html_url");
            if (!htmlUrl.StartsWith(canonicalReleasePrefix, StringComparison.Ordinal))
            {
                htmlUrl = $"https://github.com/{expectedRepository}/releases/tag/{tag}";
            }

            var title = GetString(root, "name");
            if (title.Length == 0)
            {
                title = tag;
            }

            var notes = GetString(root, "body").Trim();
            return new UpdateRelease(version, tag, title, notes, assets, htmlUrl);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string ParseDigest(JsonElement asset, out bool valid)
    {
        valid = true;
        if (!asset.TryGetProperty("digest", out var digestElement)
            || digestElement.ValueKind == JsonValueKind.Null)
        {
            return null!;
        }

        if (digestElement.ValueKind != JsonValueKind.String)
        {
            valid = false;
            return null!;
        }

        var digest = digestElement.GetString() ?? string.Empty;
        if (digest.Length == 0)
        {
            return null!;
        }

        const string prefix = "sha256:";
        if (!digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            valid = false;
            return null!;
        }

        var hash = digest[prefix.Length..];
        valid = hash.Length == 64 && hash.All(Uri.IsHexDigit);
        return valid ? hash : null!;
    }

    private static string GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;

    private static bool TryGetBoolean(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property)
        && property.ValueKind == JsonValueKind.True;
}
