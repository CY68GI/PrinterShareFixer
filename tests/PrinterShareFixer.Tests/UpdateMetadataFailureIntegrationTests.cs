using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json.Nodes;
using PrinterShareFixer.Core.Update;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

[Trait("Category", "UpdateIntegration")]
[Collection("UpdateIntegration")]
public sealed class UpdateMetadataFailureIntegrationTests
{
    [Fact]
    public async Task BlockedGitHub_ReportsManualDownloadAndIgnoresLegacyMirrorVariables()
    {
        await using var server = new LoopbackHttpServer();
        server.Map("/api/github", LoopbackHttpResponse.Text(403, "blocked"));
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        var originalMirror = Environment.GetEnvironmentVariable("PSF_UPDATE_MIRROR");
        var originalMirrors = Environment.GetEnvironmentVariable("PSF_UPDATE_MIRRORS");

        try
        {
            Environment.SetEnvironmentVariable("PSF_UPDATE_MIRROR", "https://mirror.invalid/{asset}");
            Environment.SetEnvironmentVariable("PSF_UPDATE_MIRRORS", "https://proxy.invalid/{url}");
            var check = await UpdateChecker.CheckAsync(
                client,
                DateTimeOffset.UtcNow,
                CancellationToken.None,
                new Uri(server.Url("/api/github")));

            Assert.Equal(UpdateCheckStatus.Failed, check.Status);
            Assert.Contains(UpdateChecker.ReleasesPageUrl, check.Message, StringComparison.Ordinal);
            Assert.Single(server.Requests);
            Assert.Equal("/api/github", server.Requests[0].Path);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PSF_UPDATE_MIRROR", originalMirror);
            Environment.SetEnvironmentVariable("PSF_UPDATE_MIRRORS", originalMirrors);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("sha256:not-a-sha256")]
    [InlineData("sha256:0123456789abcdef")]
    public async Task MissingMalformedOrTruncatedDigest_IsRejectedBeforePackageDownload(string? digest)
    {
        await using var server = new LoopbackHttpServer();
        var package = UpdateDeliveryTestKit.CreatePackage();
        var packageRequests = new ConcurrentQueue<string>();
        var metadata = JsonNode.Parse(UpdateDeliveryTestKit.CreateGitHubMetadata(
            package,
            UpdateIntegrationRoutes.CanonicalAssetUrl(package)))!.AsObject();
        var asset = metadata["assets"]!.AsArray()[0]!.AsObject();
        if (digest is null)
        {
            asset.Remove("digest");
        }
        else
        {
            asset["digest"] = digest;
        }

        server.Map("/api/github", LoopbackHttpResponse.Text(200, metadata.ToJsonString()));
        UpdateIntegrationRoutes.MapPackage(server, $"/github/{package.Name}", package, packageRequests);
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));

        var check = await UpdateChecker.CheckAsync(
            client,
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            new Uri(server.Url("/api/github")));

        Assert.Equal(UpdateCheckStatus.Failed, check.Status);
        Assert.Contains(UpdateChecker.ReleasesPageUrl, check.Message, StringComparison.Ordinal);
        Assert.Empty(packageRequests);
    }

    [Fact]
    public async Task AssetDigestDoesNotMatchDownloadedPackage_PackageIsDeleted()
    {
        await using var server = new LoopbackHttpServer();
        var package = UpdateDeliveryTestKit.CreatePackage();
        var alteredBytes = package.Bytes.ToArray();
        alteredBytes[^1] ^= 0x5A;
        var metadata = UpdateDeliveryTestKit.CreateGitHubMetadata(
            package,
            UpdateIntegrationRoutes.CanonicalAssetUrl(package));
        server.Map("/api/github", LoopbackHttpResponse.Text(200, metadata));
        server.Map($"/github/{package.Name}", new LoopbackHttpResponse(200, alteredBytes));
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        using var workspace = new UpdateIntegrationWorkspace();

        var check = await UpdateChecker.CheckAsync(
            client,
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            new Uri(server.Url("/api/github")));
        Assert.NotNull(check.Release);

        var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
            GitHubUpdateDownloader.DownloadAndStageAsync(
                check.Release,
                currentIsSelfContained: false,
                client,
                new UpdateDownloadOptions { StagingRootDirectory = workspace.StagingRoot }));

        Assert.Equal(UpdateIntegrityFailureCategories.Sha256Mismatch, exception.FailureCategory);
        Assert.Equal("unchanged", workspace.SentinelText);
        if (Directory.Exists(workspace.StagingRoot))
        {
            Assert.Empty(Directory.EnumerateFiles(workspace.StagingRoot, "*.zip", SearchOption.AllDirectories));
            Assert.Empty(Directory.EnumerateFiles(workspace.StagingRoot, "*.partial", SearchOption.AllDirectories));
        }
    }
}
