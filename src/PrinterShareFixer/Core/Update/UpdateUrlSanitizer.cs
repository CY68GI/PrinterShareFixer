using System.Text;

namespace PrinterShareFixer.Core.Update;

/// <summary>Removes credentials, queries and fragments before a URL is shown in diagnostics.</summary>
public static class UpdateUrlSanitizer
{
    public static string SanitizeForDisplay(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return "[无效或不可展示的地址]";
        }

        var builder = new StringBuilder()
            .Append(uri.Scheme)
            .Append("://")
            .Append(uri.IdnHost);

        if (!uri.IsDefaultPort)
        {
            builder.Append(':').Append(uri.Port);
        }

        builder.Append(uri.AbsolutePath);
        return builder.ToString();
    }
}
