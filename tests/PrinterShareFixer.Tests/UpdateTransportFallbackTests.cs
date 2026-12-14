using System.Net;
using System.Net.Http;
using PrinterShareFixer.Core.Update;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

public sealed class UpdateTransportFallbackTests
{
    [Fact]
    public async Task GiteeHashMismatch_FallsBackOnceToGithubUsingOriginalGithubHash()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var altered = package.Bytes.ToArray();
        altered[^1] ^= 0x5A;
        var handler = new TransportHandler(async request =>
        {
            if (IsProbe(request))
            {
                if (request.RequestUri!.Host == "github.com")
                {
                    await Task.Delay(30);
                }

                return RangeResponse();
            }

            return request.RequestUri!.Host == "gitee.com"
                ? BytesResponse(altered)
                : BytesResponse(package.Bytes);
        });
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();
        var attempts = new List<UpdateDownloadAttempt>();

        try
        {
            var staged = await GitHubUpdateDownloader.DownloadAndStageAsync(
                CreateRelease(package),
                false,
                client,
                new UpdateDownloadOptions
                {
                    StagingRootDirectory = staging,
                    ProbeTimeout = TimeSpan.FromSeconds(1),
                },
                attemptObserver: attempts.Add);

            Assert.Equal(2, attempts.Count);
            Assert.Equal(UpdateTransportProvider.Gitee, attempts[0].Provider);
            Assert.Equal(UpdateIntegrityFailureCategories.Sha256Mismatch, attempts[0].FailureCategory);
            Assert.Equal(UpdateTransportProvider.GitHub, attempts[1].Provider);
            Assert.True(attempts[1].Succeeded);
            Assert.Equal("SHA-256", attempts[1].IntegrityResult);
            Assert.Equal(UpdateTransportProvider.GitHub, staged.TransportProvider);
            Assert.Equal(package.Sha256, staged.Asset.Sha256);
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    [Fact]
    public async Task BothTransportDownloadsFail_StopsAfterExactlyTwoAttempts()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var handler = new TransportHandler(request => Task.FromResult(
            IsProbe(request)
                ? RangeResponse()
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var client = new HttpClient(handler);
        var staging = CreateStagingPath();
        var attempts = new List<UpdateDownloadAttempt>();

        try
        {
            var exception = await Assert.ThrowsAsync<UpdateDownloadException>(() =>
                GitHubUpdateDownloader.DownloadAndStageAsync(
                    CreateRelease(package),
                    false,
                    client,
                    new UpdateDownloadOptions
                    {
                        StagingRootDirectory = staging,
                        ProbeTimeout = TimeSpan.FromSeconds(1),
                    },
                    attemptObserver: attempts.Add));

            Assert.Equal(2, exception.Attempts.Count);
            Assert.Equal(2, attempts.Count);
            Assert.All(exception.Attempts, attempt => Assert.Equal(UpdateDownloadAttemptState.HttpError, attempt.State));
            Assert.Equal(
                new[] { UpdateTransportProvider.Gitee, UpdateTransportProvider.GitHub },
                exception.Attempts.Select(attempt => attempt.Provider));
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ArbitraryGiteeUrl_IsNeverRequested()
    {
        var package = UpdateDeliveryTestKit.CreatePackage();
        var handler = new TransportHandler(request => request.Headers.Range is not null
            ? throw new InvalidOperationException("GitHub-only downloads must not probe.")
            : Task.FromResult(BytesResponse(package.Bytes)));
        using var client = new HttpClient(handler);
        var release = CreateRelease(package);
        var asset = release.Assets[0] with
        {
            GiteeTransport = new UpdateTransport(
                UpdateTransportProvider.Gitee,
                new Uri("https://example.invalid/arbitrary.zip")),
        };
        release = release with { Assets = [asset] };
        var staging = CreateStagingPath();

        try
        {
            await GitHubUpdateDownloader.DownloadAndStageAsync(
                release,
                false,
                client,
                new UpdateDownloadOptions { StagingRootDirectory = staging });

            Assert.DoesNotContain(handler.Requests, uri => uri.Host == "example.invalid");
            Assert.Single(handler.Requests);
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static UpdateRelease CreateRelease(TestPackage package)
    {
        var name = package.Name;
        var asset = new UpdateAsset(
            name,
            package.Size,
            package.Sha256,
            $"https://github.com/{UpdateDeliveryTestKit.Repository}/releases/download/v1.7.0/{name}")
        {
            GiteeTransport = new UpdateTransport(
                UpdateTransportProvider.Gitee,
                new Uri($"https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/42/download/{name}")),
        };
        return new UpdateRelease(
            new Version(1, 7, 0),
            "v1.7.0",
            "v1.7.0",
            string.Empty,
            [asset],
            $"https://github.com/{UpdateDeliveryTestKit.Repository}/releases/tag/v1.7.0");
    }

    private static bool IsProbe(HttpRequestMessage request) => request.Headers.Range is not null;

    private static HttpResponseMessage RangeResponse()
    {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
        {
            Content = new ByteArrayContent([0x50]),
        };
        response.Content.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(0, 0, 1000);
        return response;
    }

    private static HttpResponseMessage BytesResponse(byte[] bytes) => new(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(bytes),
    };

    private static string CreateStagingPath() =>
        Path.Combine(Path.GetTempPath(), $"PrinterShareFixer-fallback-{Guid.NewGuid():N}");

    private sealed class TransportHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return responder(request);
        }
    }
}
