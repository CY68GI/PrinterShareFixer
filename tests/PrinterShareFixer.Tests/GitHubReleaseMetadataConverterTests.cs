using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class GitHubReleaseMetadataConverterTests
{
    private const string Repository = "CY68GI/PrinterShareFixer";
    private const string Sha256 = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    [Fact]
    public void Convert_ValidMetadata_PreservesReleaseAndAssetBehavior()
    {
        var trusted = GitHubReleaseMetadataConverter.Convert(CreateMetadata(), Repository);

        Assert.NotNull(trusted);
        Assert.Equal(new Version(1, 7, 0), trusted.Version);
        Assert.Equal("v1.7.0 notes", trusted.Title);
        Assert.Equal("First line\nSecond line", trusted.Notes);
        Assert.Equal(Sha256, Assert.Single(trusted.Assets).Sha256);
        Assert.Contains("requires-dotnet", trusted.FindPackage(false)?.Name);
    }

    [Fact]
    public void Convert_AssetFromDifferentRepository_IsRejected()
    {
        var metadata = CreateMetadata().Replace(
            "https://github.com/CY68GI/PrinterShareFixer/releases/download/",
            "https://github.com/someone/fork/releases/download/",
            StringComparison.Ordinal);

        Assert.Null(GitHubReleaseMetadataConverter.Convert(metadata, Repository));
    }

    [Fact]
    public void Convert_MalformedDigest_IsRejected()
    {
        var metadata = CreateMetadata().Replace(Sha256, "not-a-sha256", StringComparison.Ordinal);

        Assert.Null(GitHubReleaseMetadataConverter.Convert(metadata, Repository));
    }

    [Fact]
    public void Convert_MissingDigestForZip_IsRejected()
    {
        var metadata = System.Text.RegularExpressions.Regex.Replace(
            CreateMetadata(),
            ",\\s*\"digest\"\\s*:\\s*\"sha256:[A-Fa-f0-9]+\"",
            string.Empty);

        Assert.Null(GitHubReleaseMetadataConverter.Convert(metadata, Repository));
    }

    [Fact]
    public void Convert_PrereleaseOrDraft_IsRejected()
    {
        var prerelease = CreateMetadata().Replace("\"prerelease\": false", "\"prerelease\": true", StringComparison.Ordinal);
        var draft = CreateMetadata().Replace("\"draft\": false", "\"draft\": true", StringComparison.Ordinal);

        Assert.Null(GitHubReleaseMetadataConverter.Convert(prerelease, Repository));
        Assert.Null(GitHubReleaseMetadataConverter.Convert(draft, Repository));
    }

    [Fact]
    public void Convert_NonCanonicalHtmlUrl_FallsBackToCanonicalTagPage()
    {
        var metadata = CreateMetadata().Replace(
            "https://github.com/CY68GI/PrinterShareFixer/releases/tag/v1.7.0",
            "https://example.invalid/release",
            StringComparison.Ordinal);

        var trusted = GitHubReleaseMetadataConverter.Convert(metadata, Repository);

        Assert.Equal(
            "https://github.com/CY68GI/PrinterShareFixer/releases/tag/v1.7.0",
            trusted?.HtmlUrl);
    }

    private static string CreateMetadata() => $$"""
        {
          "tag_name": "v1.7.0",
          "name": "v1.7.0 notes",
          "body": "First line\nSecond line\n",
          "html_url": "https://github.com/CY68GI/PrinterShareFixer/releases/tag/v1.7.0",
          "draft": false,
          "prerelease": false,
          "assets": [
            {
              "name": "PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip",
              "browser_download_url": "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip",
              "size": 123456,
              "digest": "sha256:{{Sha256}}"
            }
          ]
        }
        """;
}
