using System.Net;
using System.Net.Http;

namespace PrinterShareFixer.Core.Update;

/// <summary>Validates canonical update URLs and follows only provider-owned redirects.</summary>
internal static class UpdateTransportPolicy
{
    internal const int MaximumRedirects = 5;

    internal static bool TryCreateGitHubTransport(
        string? value,
        string repository,
        string tagName,
        string assetName,
        out UpdateTransport transport) =>
        TryCreateCanonicalTransport(
            UpdateTransportProvider.GitHub,
            value,
            expectedPath: $"{repository}/releases/download/{tagName}/{assetName}",
            out transport);

    internal static bool TryCreateGiteeTransport(
        string? value,
        string repository,
        string assetName,
        out UpdateTransport transport)
    {
        transport = null!;
        if (!TryParseSecureUri(value, out var uri)
            || !string.Equals(uri.Host, "gitee.com", StringComparison.OrdinalIgnoreCase)
            || uri.AbsolutePath.Contains("%2f", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.None);
        var repositorySegments = repository.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 6
            || repositorySegments.Length != 2
            || !string.Equals(segments[0], repositorySegments[0], StringComparison.Ordinal)
            || !string.Equals(segments[1], repositorySegments[1], StringComparison.Ordinal)
            || !string.Equals(segments[2], "attach_files", StringComparison.Ordinal)
            || !long.TryParse(segments[3], out var attachmentId)
            || attachmentId <= 0
            || !string.Equals(segments[4], "download", StringComparison.Ordinal)
            || !string.Equals(Uri.UnescapeDataString(segments[5]), assetName, StringComparison.Ordinal))
        {
            return false;
        }

        transport = new UpdateTransport(UpdateTransportProvider.Gitee, uri);
        return true;
    }

    internal static bool IsTrustedRedirect(UpdateTransportProvider provider, Uri uri)
    {
        if (!TryValidateSecureUri(uri))
        {
            return false;
        }

        return provider switch
        {
            UpdateTransportProvider.GitHub =>
                string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase),
            UpdateTransportProvider.Gitee =>
                string.Equals(uri.Host, "gitee.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".gitee.com", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    internal static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        UpdateTransport transport,
        HttpMethod method,
        HttpCompletionOption completionOption,
        Action<HttpRequestMessage>? configureRequest,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(method);

        var currentUri = transport.Uri;
        for (var redirectCount = 0; ; redirectCount++)
        {
            using var request = new HttpRequestMessage(method, currentUri);
            configureRequest?.Invoke(request);
            var response = await client.SendAsync(request, completionOption, cancellationToken).ConfigureAwait(false);
            if (!IsRedirect(response.StatusCode))
            {
                return response;
            }

            var location = response.Headers.Location;
            if (location is null)
            {
                response.Dispose();
                throw new UpdatePackageValidationException(
                    $"{transport.DisplayName} 资产请求返回了缺少目标地址的重定向。",
                    UpdateIntegrityFailureCategories.InvalidRedirect);
            }

            var nextUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
            if (redirectCount >= MaximumRedirects
                || !IsTrustedRedirect(transport.Provider, nextUri))
            {
                response.Dispose();
                throw new UpdatePackageValidationException(
                    $"{transport.DisplayName} 资产请求被重定向到不受信任或过多的目标地址。",
                    UpdateIntegrityFailureCategories.InvalidRedirect);
            }

            response.Dispose();
            currentUri = nextUri;
        }
    }

    private static bool TryCreateCanonicalTransport(
        UpdateTransportProvider provider,
        string? value,
        string expectedPath,
        out UpdateTransport transport)
    {
        transport = null!;
        if (!TryParseSecureUri(value, out var uri)
            || !IsTrustedRedirect(provider, uri))
        {
            return false;
        }

        var actualPath = uri.AbsolutePath.Trim('/');
        var normalizedExpectedPath = expectedPath.Trim('/');
        if (!string.Equals(actualPath, normalizedExpectedPath, StringComparison.Ordinal))
        {
            return false;
        }

        transport = new UpdateTransport(provider, uri);
        return true;
    }

    private static bool TryParseSecureUri(string? value, out Uri uri)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var candidate))
        {
            uri = candidate;
            return TryValidateSecureUri(uri);
        }

        uri = null!;
        return false;
    }

    private static bool TryValidateSecureUri(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps
        && string.IsNullOrEmpty(uri.UserInfo)
        && uri.IsDefaultPort;

    private static bool IsRedirect(HttpStatusCode statusCode) => statusCode is
        HttpStatusCode.MovedPermanently
        or HttpStatusCode.Redirect
        or HttpStatusCode.RedirectMethod
        or HttpStatusCode.TemporaryRedirect
        or HttpStatusCode.PermanentRedirect;
}
