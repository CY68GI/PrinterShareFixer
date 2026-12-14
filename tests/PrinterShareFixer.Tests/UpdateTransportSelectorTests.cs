using System.Net;
using System.Net.Http;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests;

public sealed class UpdateTransportSelectorTests
{
    private const string Tag = "v1.8.0";
    private const string AssetName = "PrinterShareFixer-1.8.0-win-x64-requires-dotnet.zip";

    [Fact]
    public async Task FasterGitee_IsFirstWithGithubFallback()
    {
        var selection = await SelectAsync(async (request, token) =>
        {
            await Task.Delay(request.RequestUri!.Host == "gitee.com" ? 5 : 50, token);
            return RangeResponse();
        });

        Assert.Equal(
            [UpdateTransportProvider.Gitee, UpdateTransportProvider.GitHub],
            selection.OrderedTransports.Select(transport => transport.Provider));
        Assert.Equal("Gitee 探测延迟最低", selection.Reason);
    }

    [Fact]
    public async Task FasterGithub_IsFirstWithGiteeFallback()
    {
        var selection = await SelectAsync(async (request, token) =>
        {
            await Task.Delay(request.RequestUri!.Host == "github.com" ? 5 : 50, token);
            return RangeResponse();
        });

        Assert.Equal(
            [UpdateTransportProvider.GitHub, UpdateTransportProvider.Gitee],
            selection.OrderedTransports.Select(transport => transport.Provider));
        Assert.Equal("GitHub 探测延迟最低", selection.Reason);
    }

    [Fact]
    public async Task FailedEndpoint_IsStillTheSingleFallbackAfterTheSuccessfulEndpoint()
    {
        var selection = await SelectAsync((request, _) => request.RequestUri!.Host == "gitee.com"
            ? throw new HttpRequestException("offline")
            : Task.FromResult(RangeResponse()));

        Assert.Equal(UpdateTransportProvider.GitHub, selection.OrderedTransports[0].Provider);
        Assert.Equal(UpdateTransportProvider.Gitee, selection.OrderedTransports[1].Provider);
        Assert.Equal("GitHub 是唯一探测成功的端点", selection.Reason);
    }

    [Fact]
    public async Task BothFailedProbes_KeepDeterministicGithubThenGiteeOrder()
    {
        var selection = await SelectAsync((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        Assert.Equal(2, selection.OrderedTransports.Count);
        Assert.Equal(UpdateTransportProvider.GitHub, selection.OrderedTransports[0].Provider);
        Assert.Equal(UpdateTransportProvider.Gitee, selection.OrderedTransports[1].Provider);
    }

    [Fact]
    public async Task GitHubOnlyNeverIssuesAProbeRequest()
    {
        var handler = new ProbeHandler((_, _) => Task.FromResult(RangeResponse()));
        using var client = new HttpClient(handler);
        var release = CreateRelease(includeGitee: false);

        var selection = await UpdateTransportSelector.SelectAsync(
            release,
            release.Assets[0],
            client);

        Assert.Single(selection.OrderedTransports);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task InvalidOrArbitraryGiteeUrl_IsExcludedFromTheSelection()
    {
        var handler = new ProbeHandler((_, _) => Task.FromResult(RangeResponse()));
        using var client = new HttpClient(handler);
        var release = CreateRelease();
        var asset = release.Assets[0] with
        {
            GiteeTransport = new UpdateTransport(
                UpdateTransportProvider.Gitee,
                new Uri($"https://example.invalid/{AssetName}")),
        };

        var selection = await UpdateTransportSelector.SelectAsync(release, asset, client);

        Assert.Equal([UpdateTransportProvider.GitHub], selection.OrderedTransports.Select(item => item.Provider));
        Assert.Empty(handler.Requests);
    }

    private static async Task<UpdateTransportSelection> SelectAsync(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        using var client = new HttpClient(new ProbeHandler(responder));
        var release = CreateRelease();
        return await UpdateTransportSelector.SelectAsync(
            release,
            release.Assets[0],
            client,
            TimeSpan.FromSeconds(1));
    }

    private static UpdateRelease CreateRelease(bool includeGitee = true)
    {
        var asset = new UpdateAsset(
            AssetName,
            1000,
            new string('A', 64),
            $"https://github.com/CY68GI/PrinterShareFixer/releases/download/{Tag}/{AssetName}");
        if (includeGitee)
        {
            asset = asset with
            {
                GiteeTransport = new UpdateTransport(
                UpdateTransportProvider.Gitee,
                new Uri($"https://gitee.com/CY68EWZRY/PrinterShareFixer/attach_files/42/download/{AssetName}")),
            };
        }

        return new UpdateRelease(
            new Version(1, 8, 0),
            Tag,
            Tag,
            string.Empty,
            [asset],
            $"https://github.com/CY68GI/PrinterShareFixer/releases/tag/{Tag}");
    }

    private static HttpResponseMessage RangeResponse()
    {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
        {
            Content = new ByteArrayContent([0x50]),
        };
        response.Content.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(0, 0, 100);
        return response;
    }

    private sealed class ProbeHandler(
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
