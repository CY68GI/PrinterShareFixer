using System.Net;
using System.Net.Http;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateTransportProbeTests
{
    private const string Repository = "CY68GI/PrinterShareFixer";
    private const string Tag = "v1.8.0";
    private const string AssetName = "PrinterShareFixer-1.8.0-win-x64-requires-dotnet.zip";

    [Fact]
    public async Task ConcurrentProbes_MeasureEachMatchingEndpointAndOnlyReadOneByte()
    {
        var github = CreateGitHubTransport();
        var gitee = CreateGiteeTransport();
        var handler = new ProbeHandler(async (request, token) =>
        {
            var delay = request.RequestUri?.Host == "gitee.com" ? 10 : 60;
            await Task.Delay(delay, token);
            return RangeResponse();
        });
        using var client = new HttpClient(handler);

        var results = await UpdateTransportProbe.ProbeAsync(
            [github, gitee],
            Repository,
            Tag,
            AssetName,
            client,
            TimeSpan.FromSeconds(1));

        Assert.All(results, result => Assert.True(result.Succeeded));
        Assert.All(handler.Requests, request => Assert.Equal("bytes=0-0", request.Range));
        Assert.True(results.Single(result => result.Transport.Provider == UpdateTransportProvider.Gitee).Latency
            < results.Single(result => result.Transport.Provider == UpdateTransportProvider.GitHub).Latency);
    }

    [Fact]
    public async Task ConcurrentProbes_CanMeasureGitHubAsFaster()
    {
        var handler = new ProbeHandler(async (request, token) =>
        {
            var delay = request.RequestUri?.Host == "github.com" ? 10 : 60;
            await Task.Delay(delay, token);
            return RangeResponse();
        });
        using var client = new HttpClient(handler);

        var results = await UpdateTransportProbe.ProbeAsync(
            [CreateGitHubTransport(), CreateGiteeTransport()],
            Repository,
            Tag,
            AssetName,
            client,
            TimeSpan.FromSeconds(1));

        Assert.All(results, result => Assert.True(result.Succeeded));
        Assert.True(results.Single(result => result.Transport.Provider == UpdateTransportProvider.GitHub).Latency
            < results.Single(result => result.Transport.Provider == UpdateTransportProvider.Gitee).Latency);
    }

    [Fact]
    public async Task OneFailureOrTimeout_DoesNotHideTheSuccessfulEndpoint()
    {
        var handler = new ProbeHandler(async (request, token) =>
        {
            if (request.RequestUri?.Host == "gitee.com")
            {
                throw new HttpRequestException("offline");
            }

            return await Task.FromResult(RangeResponse());
        });
        using var client = new HttpClient(handler);

        var results = await UpdateTransportProbe.ProbeAsync(
            [CreateGitHubTransport(), CreateGiteeTransport()],
            Repository,
            Tag,
            AssetName,
            client,
            TimeSpan.FromMilliseconds(100));

        Assert.True(results.Single(result => result.Transport.Provider == UpdateTransportProvider.GitHub).Succeeded);
        Assert.Equal("Network", results.Single(result => result.Transport.Provider == UpdateTransportProvider.Gitee).FailureCategory);
    }

    [Fact]
    public async Task OneTimeout_DoesNotHideTheSuccessfulEndpoint()
    {
        var handler = new ProbeHandler(async (request, token) =>
        {
            if (request.RequestUri?.Host == "gitee.com")
            {
                await Task.Delay(TimeSpan.FromSeconds(5), token);
            }

            return RangeResponse();
        });
        using var client = new HttpClient(handler);

        var results = await UpdateTransportProbe.ProbeAsync(
            [CreateGitHubTransport(), CreateGiteeTransport()],
            Repository,
            Tag,
            AssetName,
            client,
            TimeSpan.FromMilliseconds(50));

        Assert.True(results.Single(result => result.Transport.Provider == UpdateTransportProvider.GitHub).Succeeded);
        Assert.Equal("Timeout", results.Single(result => result.Transport.Provider == UpdateTransportProvider.Gitee).FailureCategory);
    }

    [Fact]
    public async Task BothFailures_ReturnTwoFailedProbeResults()
    {
        using var client = new HttpClient(new ProbeHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));

        var results = await UpdateTransportProbe.ProbeAsync(
            [CreateGitHubTransport(), CreateGiteeTransport()],
            Repository,
            Tag,
            AssetName,
            client,
            TimeSpan.FromSeconds(1));

        Assert.Equal(2, results.Count);
        Assert.All(results, result => Assert.False(result.Succeeded));
        Assert.All(results, result => Assert.Equal("Http", result.FailureCategory));
    }

    [Fact]
    public async Task MalformedPartialResponse_IsRejected()
    {
        using var client = new HttpClient(new ProbeHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent([0x4D]),
            })));

        var result = Assert.Single(await UpdateTransportProbe.ProbeAsync(
            [CreateGitHubTransport()],
            Repository,
            Tag,
            AssetName,
            client,
            TimeSpan.FromSeconds(1)));

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRange", result.FailureCategory);
    }

    [Fact]
    public async Task ExternalCancellation_IsPropagated()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var client = new HttpClient(new ProbeHandler(async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), token);
            return RangeResponse();
        }));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => UpdateTransportProbe.ProbeAsync(
            [CreateGitHubTransport()],
            Repository,
            Tag,
            AssetName,
            client,
            TimeSpan.FromSeconds(2),
            cancellation.Token));
    }

    private static UpdateTransport CreateGitHubTransport() => new(
        UpdateTransportProvider.GitHub,
        new Uri($"https://github.com/{Repository}/releases/download/{Tag}/{AssetName}"));

    private static UpdateTransport CreateGiteeTransport() => new(
        UpdateTransportProvider.Gitee,
        new Uri($"https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/42/download/{AssetName}"));

    private static HttpResponseMessage RangeResponse()
    {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
        {
            Content = new ByteArrayContent([0x50]),
        };
        response.Content.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(0, 0, 10);
        return response;
    }

    private sealed class ProbeHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<RequestSnapshot> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(new(
                request.RequestUri!,
                request.Headers.Range?.ToString()));
            return await responder(request, cancellationToken);
        }
    }

    private sealed record RequestSnapshot(Uri Uri, string? Range);
}
