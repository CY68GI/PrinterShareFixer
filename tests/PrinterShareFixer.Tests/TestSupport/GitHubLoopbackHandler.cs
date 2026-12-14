using System.Net.Http;

namespace PrinterShareFixer.Tests.TestSupport;

/// <summary>Maps canonical GitHub update URLs onto the loopback HTTP fixture.</summary>
internal sealed class GitHubLoopbackHandler(LoopbackHttpServer server) : DelegatingHandler(new HttpClientHandler())
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var uri = request.RequestUri;
        if (uri is null || !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var path = $"/github/{Path.GetFileName(uri.AbsolutePath)}";

        using var mappedRequest = new HttpRequestMessage(request.Method, new Uri(server.BaseUri, path.TrimStart('/')))
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy,
        };
        foreach (var header in request.Headers)
        {
            mappedRequest.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (request.Content is not null)
        {
            mappedRequest.Content = request.Content;
        }

        return await base.SendAsync(mappedRequest, cancellationToken).ConfigureAwait(false);
    }

    public static HttpClient CreateClient(LoopbackHttpServer server, TimeSpan? timeout = null) => new(
        new GitHubLoopbackHandler(server),
        disposeHandler: true)
    {
        Timeout = timeout ?? TimeSpan.FromSeconds(10),
    };
}
