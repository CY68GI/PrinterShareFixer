using System.Net;
using System.Net.Http;
using System.Text.Json;
using PrinterShareFixer.Core.Update;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

public sealed class GiteeUpdateFlowIntegrationTests
{
    private static readonly Uri GiteeApiUri = new("https://fixture.invalid/api/gitee-release");

    [Fact]
    public async Task ExactGiteeAttachment_IsMeasuredSelectedAndSafelyStaged()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var release = UpdateDeliveryTestKit.CreateRelease(
            package,
            UpdateIntegrationRoutes.CanonicalAssetUrl(package));
        var handler = new RoutingHandler(async (request, token) =>
        {
            if (request.RequestUri == GiteeApiUri)
            {
                return JsonResponse(CreateGiteeMetadata(package));
            }

            if (request.Headers.Range is not null)
            {
                await Task.Delay(request.RequestUri!.Host == "gitee.com" ? 5 : 40, token);
                return RangeResponse();
            }

            return request.RequestUri!.Host == "gitee.com"
                ? BytesResponse(package.Bytes)
                : new HttpResponseMessage(HttpStatusCode.InternalServerError);
        });
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath(package);
        var attempts = new List<UpdateDownloadAttempt>();

        try
        {
            var staged = await UpdateDownloader.DownloadAndStageAsync(
                release,
                currentIsSelfContained: false,
                client,
                new UpdateDownloadOptions
                {
                    StagingRootDirectory = staging,
                    ProbeTimeout = TimeSpan.FromSeconds(1),
                    GiteeLookupTimeout = TimeSpan.FromSeconds(1),
                },
                progress: null,
                attempts.Add,
                GiteeApiUri,
                CancellationToken.None);

            Assert.Equal(UpdateTransportProvider.Gitee, staged.TransportProvider);
            Assert.Equal(UpdateTransportProvider.Gitee, Assert.Single(attempts).Provider);
            Assert.Equal(1, handler.Requests.Count(requestUri => requestUri == GiteeApiUri));
            Assert.True(File.Exists(Path.Combine(staged.AppDirectory, "PrinterShareFixer.exe")));
        }
        finally
        {
            DeleteDirectory(staging);
        }
    }

    [Fact]
    public async Task UnavailableGiteeApi_ContinuesWithGithubWithoutProbing()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var release = UpdateDeliveryTestKit.CreateRelease(
            package,
            UpdateIntegrationRoutes.CanonicalAssetUrl(package));
        var handler = new RoutingHandler((request, _) =>
        {
            if (request.RequestUri == GiteeApiUri)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }

            if (request.Headers.Range is not null)
            {
                throw new InvalidOperationException("GitHub-only routing must not probe when Gitee has no candidate.");
            }

            return Task.FromResult(BytesResponse(package.Bytes));
        });
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath(package);

        try
        {
            var staged = await UpdateDownloader.DownloadAndStageAsync(
                release,
                currentIsSelfContained: false,
                client,
                new UpdateDownloadOptions
                {
                    StagingRootDirectory = staging,
                    GiteeLookupTimeout = TimeSpan.FromSeconds(1),
                },
                progress: null,
                attemptObserver: null,
                GiteeApiUri,
                CancellationToken.None);

            Assert.Equal(UpdateTransportProvider.GitHub, staged.TransportProvider);
            Assert.Equal(2, handler.Requests.Count);
            Assert.Single(handler.Requests, uri => uri == GiteeApiUri);
            Assert.Single(handler.Requests, uri => uri.Host == "github.com");
        }
        finally
        {
            DeleteDirectory(staging);
        }
    }

    [Fact]
    public async Task BothMatchingTransportsFail_StagesNothingAndShowsBothManualPages()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var release = UpdateDeliveryTestKit.CreateRelease(
            package,
            UpdateIntegrationRoutes.CanonicalAssetUrl(package));
        var handler = new RoutingHandler((request, _) =>
        {
            if (request.RequestUri == GiteeApiUri)
            {
                return Task.FromResult(JsonResponse(CreateGiteeMetadata(package)));
            }

            return Task.FromResult(request.Headers.Range is not null
                ? RangeResponse()
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath(package);

        try
        {
            var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                UpdateDownloader.DownloadAndStageAsync(
                    release,
                    currentIsSelfContained: false,
                    client,
                    new UpdateDownloadOptions
                    {
                        StagingRootDirectory = staging,
                        ProbeTimeout = TimeSpan.FromSeconds(1),
                        GiteeLookupTimeout = TimeSpan.FromSeconds(1),
                    },
                    progress: null,
                    attemptObserver: null,
                    GiteeApiUri,
                    CancellationToken.None));

            Assert.Equal(2, exception.Attempts.Count);
            var guidance = UpdateDeliveryMessages.FormatDownloadFailure(
                exception,
                UpdateChecker.ReleasesPageUrl,
                UpdateChecker.GiteeReleasesPageUrl,
                UpdateMessageSurface.Cli);
            Assert.Contains(UpdateChecker.ReleasesPageUrl, guidance, StringComparison.Ordinal);
            Assert.Contains(UpdateChecker.GiteeReleasesPageUrl, guidance, StringComparison.Ordinal);
            if (Directory.Exists(staging))
            {
                Assert.Empty(Directory.EnumerateFiles(staging, "*.zip", SearchOption.AllDirectories));
                Assert.Empty(Directory.EnumerateFiles(staging, "*.partial", SearchOption.AllDirectories));
            }
        }
        finally
        {
            DeleteDirectory(staging);
        }
    }

    private static string CreateGiteeMetadata(TestPackage package) => JsonSerializer.Serialize(new
    {
        tag_name = "v1.7.0",
        assets = new[]
        {
            new
            {
                name = package.Name,
                size = 1,
                digest = "sha256:not-used",
                browser_download_url =
                    $"https://gitee.com/{GiteeReleaseLocator.Repository}/attach_files/42/download/{package.Name}",
            },
        },
    });

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json),
    };

    private static HttpResponseMessage RangeResponse()
    {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
        {
            Content = new ByteArrayContent([0x50]),
        };
        response.Content.Headers.ContentRange =
            new System.Net.Http.Headers.ContentRangeHeaderValue(0, 0, 100);
        return response;
    }

    private static HttpResponseMessage BytesResponse(byte[] bytes) => new(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(bytes),
    };

    private static string CreateStagingPath(TestPackage package) =>
        Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-gitee-flow-{package.Sha256[..8]}-{Guid.NewGuid():N}");

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed class RoutingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        private readonly object _sync = new();
        private readonly List<Uri> _requests = [];

        public IReadOnlyList<Uri> Requests
        {
            get
            {
                lock (_sync)
                {
                    return _requests.ToArray();
                }
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            lock (_sync)
            {
                _requests.Add(request.RequestUri!);
            }

            return await responder(request, cancellationToken);
        }
    }
}
