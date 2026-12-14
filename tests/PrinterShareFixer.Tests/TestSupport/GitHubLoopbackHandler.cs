using System.Net.Http;

namespace PrinterShareFixer.Tests.TestSupport;

/// <summary>Maps canonical GitHub and Gitee update URLs onto the loopback HTTP fixture.</summary>
internal sealed class GitHubLoopbackHandler(LoopbackHttpServer server) : DelegatingHandler(new HttpClientHandler())
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var uri = request.RequestUri;
        if (uri is null)
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        string path;
        if (string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            path = $"/github/{Path.GetFileName(uri.AbsolutePath)}";
        }
        else if (string.Equals(uri.Host, "gitee.com", StringComparison.OrdinalIgnoreCase)
                 && uri.AbsolutePath.StartsWith("/api/v5/repos/", StringComparison.Ordinal))
        {
            path = $"/gitee/api/releases/tags/{Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath))}";
        }
        else if (string.Equals(uri.Host, "gitee.com", StringComparison.OrdinalIgnoreCase))
        {
            path = $"/gitee/{Path.GetFileName(uri.AbsolutePath)}";
        }
        else
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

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
