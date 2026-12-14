using System.Net;
using System.Net.Http;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class GiteeReleaseLocatorTests
{
    private const string AssetName = "PrinterShareFixer-1.7.0-win-x64-requires-dotnet.zip";
    private const string DownloadUrl =
        "https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/12345/download/" + AssetName;

    [Fact]
    public void Parse_MatchingAttachmentFindsExactTagAndFilename()
    {
        var transport = GiteeReleaseLocator.Parse(
            CreateMetadata(),
            expectedTag: "v1.7.0",
            expectedAssetName: AssetName);

        Assert.NotNull(transport);
        Assert.Equal(UpdateTransportProvider.Gitee, transport.Provider);
        Assert.Equal(DownloadUrl, transport.Uri.AbsoluteUri);
    }

    [Theory]
    [InlineData("{\"assets\":[]}")]
    [InlineData("{\"tag_name\":\"v1.7.0\",\"assets\":null}")]
    [InlineData("not-json")]
    [InlineData("[]")]
    public void Parse_MissingOrMalformedReleaseIsIgnored(string json)
    {
        Assert.Null(GiteeReleaseLocator.Parse(json, "v1.7.0", AssetName));
    }

    [Fact]
    public void Parse_WrongTagOrFilenameIsIgnored()
    {
        var wrongTag = CreateMetadata().Replace("\"v1.7.0\"", "\"v1.7.1\"", StringComparison.Ordinal);
        var wrongFilename = CreateMetadata().Replace(AssetName, "PrinterShareFixer-other.zip", StringComparison.Ordinal);

        Assert.Null(GiteeReleaseLocator.Parse(wrongTag, "v1.7.0", AssetName));
        Assert.Null(GiteeReleaseLocator.Parse(wrongFilename, "v1.7.0", AssetName));
    }

    [Fact]
    public void Parse_UntrustedDownloadUrlIsRejected()
    {
        var metadata = CreateMetadata().Replace(DownloadUrl, "https://example.invalid/package.zip", StringComparison.Ordinal);

        Assert.Null(GiteeReleaseLocator.Parse(metadata, "v1.7.0", AssetName));
    }

    [Fact]
    public void Parse_GiteeDigestAndSizeNeverBecomeTransportAuthority()
    {
        var metadata = CreateMetadata()
            .Replace("\"name\":", "\"digest\":\"sha256:deadbeef\",\"size\":1,\"name\":", StringComparison.Ordinal);

        var transport = GiteeReleaseLocator.Parse(metadata, "v1.7.0", AssetName);

        Assert.NotNull(transport);
        Assert.Equal(UpdateTransportProvider.Gitee, transport.Provider);
    }

    [Fact]
    public void Parse_DuplicateMatchingAttachmentsAreAmbiguousAndRejected()
    {
        var metadata = $$"""
            {
              "tag_name": "v1.7.0",
              "assets": [
                { "name": "{{AssetName}}", "browser_download_url": "{{DownloadUrl}}" },
                { "name": "{{AssetName}}", "browser_download_url": "{{DownloadUrl}}" }
              ]
            }
            """;

        Assert.Null(GiteeReleaseLocator.Parse(metadata, "v1.7.0", AssetName));
    }

    [Fact]
    public async Task LocateAsync_MissingReleaseContinuesWithoutCandidate()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var client = new HttpClient(handler);
        var release = CreateRelease();
        var apiUri = new Uri("https://fixture.invalid/api/v5/repos/CY68EWZRY/PrinterShareFixer/releases/tags/v1.7.0");

        var transport = await GiteeReleaseLocator.LocateAsync(
            client,
            release,
            release.Assets[0],
            apiUri,
            TimeSpan.FromSeconds(2),
            CancellationToken.None);

        Assert.Null(transport);
        Assert.Equal(apiUri, Assert.Single(handler.Requests));
    }

    private static string CreateMetadata() => $$"""
        {
          "tag_name": "v1.7.0",
          "assets": [
            {
              "name": "PrinterShareFixer-other.zip",
              "browser_download_url": "https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/9/download/PrinterShareFixer-other.zip"
            },
            {
              "name": "{{AssetName}}",
              "browser_download_url": "{{DownloadUrl}}"
            }
          ]
        }
        """;

    private static UpdateRelease CreateRelease() => new(
        new Version(1, 7, 0),
        "v1.7.0",
        "v1.7.0",
        string.Empty,
        [new UpdateAsset(
            AssetName,
            1234,
            new string('A', 64),
            $"https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/{AssetName}")],
        "https://github.com/CY68GI/PrinterShareFixer/releases/tag/v1.7.0");

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return responder(request, cancellationToken);
        }
    }
}
