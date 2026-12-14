using PrinterShareFixer.Core.Update;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

[Trait("Category", "UpdateIntegration")]
[Collection("UpdateIntegration")]
public sealed class GiteeStagingIntegrationTests
{
    [Fact]
    public async Task FasterGiteeEndpoint_IsSelectedAndStagedWithoutChangingGithubTrustedIdentity()
    {
        await using var server = new LoopbackHttpServer();
        var package = UpdateDeliveryTestKit.CreatePackage();
        var githubDownloads = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var giteeDownloads = new System.Collections.Concurrent.ConcurrentQueue<string>();
        server.Map("/api/github", LoopbackHttpResponse.Text(
            200,
            UpdateDeliveryTestKit.CreateGitHubMetadata(
                package,
                UpdateIntegrationRoutes.CanonicalAssetUrl(package))));
        server.Map("/gitee/api/releases/tags/v1.7.0", LoopbackHttpResponse.Text(
            200,
            UpdateDeliveryTestKit.CreateGiteeMetadata(package)));
        server.Map($"/github/{package.Name}", (request, _) =>
        {
            if (request.GetHeader("Range") is not null)
            {
                return Task.FromResult(new LoopbackHttpResponse(
                    206,
                    [0x50],
                    DelayBeforeHeaders: TimeSpan.FromMilliseconds(100),
                    Headers: new Dictionary<string, string> { ["Content-Range"] = $"bytes 0-0/{package.Size}" }));
            }

            githubDownloads.Enqueue(package.Name);
            return Task.FromResult(new LoopbackHttpResponse(200, package.Bytes));
        });
        server.Map($"/gitee/{package.Name}", (request, _) =>
        {
            if (request.GetHeader("Range") is not null)
            {
                return Task.FromResult(new LoopbackHttpResponse(
                    206,
                    [0x50],
                    Headers: new Dictionary<string, string> { ["Content-Range"] = $"bytes 0-0/{package.Size}" }));
            }

            giteeDownloads.Enqueue(package.Name);
            return Task.FromResult(new LoopbackHttpResponse(200, package.Bytes));
        });
        using var client = GitHubLoopbackHandler.CreateClient(server, TimeSpan.FromSeconds(5));
        using var workspace = new UpdateIntegrationWorkspace();
        var check = await UpdateChecker.CheckAsync(
            client,
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            new Uri(server.Url("/api/github")));
        Assert.NotNull(check.Release);

        var staged = await UpdateDownloader.DownloadAndStageAsync(
            check.Release,
            false,
            client,
            new UpdateDownloadOptions
            {
                StagingRootDirectory = workspace.StagingRoot,
                ProbeTimeout = TimeSpan.FromSeconds(1),
            },
            progress: null,
            attemptObserver: null,
            giteeApiUri: null,
            CancellationToken.None);

        Assert.Equal(UpdateTransportProvider.Gitee, staged.TransportProvider);
        Assert.Equal(package.Sha256, staged.Asset.Sha256);
        Assert.Equal(package.Size, staged.Asset.SizeBytes);
        Assert.Single(giteeDownloads);
        Assert.Empty(githubDownloads);
        Assert.Equal("unchanged", workspace.SentinelText);
    }

    [Fact]
    public async Task BothEndpointsFail_ReturnsSanitizedManualLinksForBothPlatforms()
    {
        var exception = new UpdateDownloadException(
            "both failed",
            [
                new UpdateDownloadAttempt(
                    1,
                    "https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/42/download/package.zip?token=secret",
                    UpdateDownloadAttemptState.HttpError,
                    503,
                    0,
                    TimeSpan.FromMilliseconds(30),
                    "Http",
                    "failed")
                {
                    Provider = UpdateTransportProvider.Gitee,
                },
                new UpdateDownloadAttempt(
                    2,
                    "https://github.com/CY68GI/PrinterShareFixer/releases/download/v1.7.0/package.zip?token=secret",
                    UpdateDownloadAttemptState.HttpError,
                    503,
                    0,
                    TimeSpan.FromMilliseconds(40),
                    "Http",
                    "failed"),
            ]);

        var guidance = UpdateDeliveryMessages.FormatDownloadFailure(
            exception,
            UpdateChecker.ReleasesPageUrl,
            UpdateChecker.GiteeReleasesPageUrl,
            UpdateMessageSurface.Cli);

        Assert.Contains(UpdateChecker.ReleasesPageUrl, guidance, StringComparison.Ordinal);
        Assert.Contains(UpdateChecker.GiteeReleasesPageUrl, guidance, StringComparison.Ordinal);
        Assert.Contains("Gitee Http", guidance, StringComparison.Ordinal);
        Assert.Contains("GitHub Http", guidance, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", guidance, StringComparison.Ordinal);
    }
}
