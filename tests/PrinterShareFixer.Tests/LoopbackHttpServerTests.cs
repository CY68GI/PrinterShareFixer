using System.Diagnostics;
using System.Net;
using System.Net.Http;
using PrinterShareFixer.Tests.TestSupport;

namespace PrinterShareFixer.Tests;

public sealed class LoopbackHttpServerTests
{
    [Fact]
    public async Task Fixture_SupportsGetHeadRangeAndFixedStatus()
    {
        await using var server = new LoopbackHttpServer();
        server.Map("/file", (request, _) =>
        {
            if (string.Equals(request.GetHeader("Range"), "bytes=0-0", StringComparison.Ordinal))
            {
                return Task.FromResult(new LoopbackHttpResponse(206, [0x50]));
            }

            return Task.FromResult(LoopbackHttpResponse.Text(200, "payload"));
        });
        server.Map("/error", LoopbackHttpResponse.Text(503, "unavailable"));
        using var client = new HttpClient();

        using var get = await client.GetAsync(server.Url("/file"));
        using var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, server.Url("/file")));
        using var rangeRequest = new HttpRequestMessage(HttpMethod.Get, server.Url("/file"));
        rangeRequest.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 0);
        using var range = await client.SendAsync(rangeRequest);
        using var error = await client.GetAsync(server.Url("/error"));

        Assert.Equal("payload", await get.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.Equal(HttpStatusCode.PartialContent, range.StatusCode);
        Assert.Equal([0x50], await range.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
    }

    [Fact]
    public async Task Fixture_FollowsRedirectAndHandlesDelayedHeaders()
    {
        await using var server = new LoopbackHttpServer();
        server.Map("/start", new LoopbackHttpResponse(
            302,
            [],
            Headers: new Dictionary<string, string> { ["Location"] = "/final" }));
        server.Map("/final", new LoopbackHttpResponse(
            200,
            "done"u8.ToArray(),
            DelayBeforeHeaders: TimeSpan.FromMilliseconds(80)));
        using var client = new HttpClient();
        var stopwatch = Stopwatch.StartNew();

        using var response = await client.GetAsync(server.Url("/start"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("done", await response.Content.ReadAsStringAsync());
        Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(60), $"Elapsed: {stopwatch.Elapsed}");
    }

    [Fact]
    public async Task Fixture_ForcedConnectionClosureProducesHttpRequestFailure()
    {
        await using var server = new LoopbackHttpServer();
        server.Map("/drop", new LoopbackHttpResponse(200, [], DropConnection: true));
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(server.Url("/drop")));
    }
}
