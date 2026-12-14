using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;

namespace PrinterShareFixer.Core.Update;

public sealed record UpdateEndpointProbeResult(
    UpdateTransport Transport,
    bool Succeeded,
    TimeSpan? Latency,
    int? StatusCode,
    string FailureCategory,
    string Message)
{
    public string ProviderName => Transport.DisplayName;
}

/// <summary>Measures small bounded requests to matching update endpoints without downloading the package.</summary>
public static class UpdateTransportProbe
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(2);
    private const int MaximumRedirects = 5;

    public static async Task<IReadOnlyList<UpdateEndpointProbeResult>> ProbeAsync(
        IEnumerable<UpdateTransport> transports,
        string expectedRepository,
        string expectedTag,
        string expectedAssetName,
        HttpClient client,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transports);
        ArgumentNullException.ThrowIfNull(client);
        var probeTimeout = timeout ?? DefaultTimeout;
        if (probeTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        var candidates = transports.ToArray();
        var probes = candidates.Select(transport => ProbeOneAsync(
            transport,
            expectedRepository,
            expectedTag,
            expectedAssetName,
            client,
            probeTimeout,
            cancellationToken));
        return await Task.WhenAll(probes).ConfigureAwait(false);
    }

    internal static async Task<UpdateEndpointProbeResult> ProbeOneAsync(
        UpdateTransport transport,
        string expectedRepository,
        string expectedTag,
        string expectedAssetName,
        HttpClient client,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (!IsValidInitialTransport(
                transport,
                expectedRepository,
                expectedTag,
                expectedAssetName))
        {
            return Failure(transport, null, "InvalidUrl", "探测地址不是可信的平台端点。", TimeSpan.Zero);
        }

        using var probeCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        probeCancellation.CancelAfter(timeout);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var response = await SendProbeRequestAsync(
                client,
                transport,
                probeCancellation.Token).ConfigureAwait(false);

            if (response.StatusCode is not (System.Net.HttpStatusCode.OK
                or System.Net.HttpStatusCode.PartialContent))
            {
                return Failure(
                    transport,
                    (int)response.StatusCode,
                    "Http",
                    "探测端点返回了不可用的 HTTP 状态。",
                    stopwatch.Elapsed);
            }

            if (response.StatusCode == System.Net.HttpStatusCode.PartialContent
                && !IsValidFirstByteRange(response.Content.Headers.ContentRange))
            {
                return Failure(
                    transport,
                    (int)response.StatusCode,
                    "InvalidRange",
                    "探测端点返回了无效的 Range 响应。",
                    stopwatch.Elapsed);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(probeCancellation.Token).ConfigureAwait(false);
            var firstByte = new byte[1];
            var read = await stream.ReadAsync(firstByte, probeCancellation.Token).ConfigureAwait(false);
            if (read != 1)
            {
                return Failure(
                    transport,
                    (int)response.StatusCode,
                    "EmptyResponse",
                    "探测端点没有返回可用的响应字节。",
                    stopwatch.Elapsed);
            }

            return new(
                transport,
                true,
                stopwatch.Elapsed,
                (int)response.StatusCode,
                "None",
                "探测成功。");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Failure(transport, null, "Timeout", "探测超时。", stopwatch.Elapsed);
        }
        catch (UpdatePackageValidationException exception)
            when (exception.FailureCategory == UpdateIntegrityFailureCategories.InvalidRedirect)
        {
            return Failure(transport, null, exception.FailureCategory, exception.Message, stopwatch.Elapsed);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return Failure(transport, null, "Network", "探测网络请求失败。", stopwatch.Elapsed);
        }
    }

    private static async Task<HttpResponseMessage> SendProbeRequestAsync(
        HttpClient client,
        UpdateTransport transport,
        CancellationToken cancellationToken)
    {
        return await UpdateTransportPolicy.SendAsync(
            client,
            transport,
            HttpMethod.Get,
            HttpCompletionOption.ResponseHeadersRead,
            request => request.Headers.Range = new RangeHeaderValue(0, 0),
            cancellationToken).ConfigureAwait(false);
    }

    private static bool IsValidFirstByteRange(ContentRangeHeaderValue? contentRange) =>
        contentRange is not null
        && contentRange.From == 0
        && contentRange.To == 0;

    private static UpdateEndpointProbeResult Failure(
        UpdateTransport transport,
        int? statusCode,
        string category,
        string message,
        TimeSpan elapsed) => new(
            transport,
            false,
            elapsed,
            statusCode,
            category,
            message);

    private static bool IsValidInitialTransport(
        UpdateTransport transport,
        string expectedRepository,
        string expectedTag,
        string expectedAssetName) => transport.Provider switch
    {
        UpdateTransportProvider.GitHub =>
            UpdateTransportPolicy.TryCreateGitHubTransport(
                transport.Uri.AbsoluteUri,
                expectedRepository,
                expectedTag,
                expectedAssetName,
                out var github)
            && github.Provider == transport.Provider,
        UpdateTransportProvider.Gitee =>
            UpdateTransportPolicy.TryCreateGiteeTransport(
                transport.Uri.AbsoluteUri,
                GiteeReleaseLocator.Repository,
                expectedAssetName,
                out var gitee)
            && gitee.Provider == transport.Provider,
        _ => false,
    };
}
