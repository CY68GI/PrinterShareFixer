using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PrinterShareFixer.Tests.TestSupport;

internal sealed record LoopbackHttpRequest(
    string Method,
    string Target,
    string Path,
    IReadOnlyDictionary<string, string> Headers)
{
    public string? GetHeader(string name) => Headers.TryGetValue(name, out var value) ? value : null;
}

internal sealed record LoopbackHttpResponse(
    int StatusCode,
    byte[] Body,
    TimeSpan DelayBeforeHeaders = default,
    bool DropConnection = false,
    IReadOnlyDictionary<string, string>? Headers = null,
    int? DeclaredContentLength = null,
    int? BytesToSend = null)
{
    public static LoopbackHttpResponse Text(
        int statusCode,
        string body,
        IReadOnlyDictionary<string, string>? headers = null) => new(
        statusCode,
        Encoding.UTF8.GetBytes(body),
        Headers: headers);
}

internal sealed class LoopbackHttpServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Task _acceptTask;
    private readonly ConcurrentDictionary<string, Func<LoopbackHttpRequest, CancellationToken, Task<LoopbackHttpResponse>>> _routes =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentBag<Task> _connections = [];
    private readonly ConcurrentQueue<LoopbackHttpRequest> _requests = new();

    public LoopbackHttpServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        var endpoint = (IPEndPoint)_listener.LocalEndpoint;
        BaseUri = new Uri($"http://127.0.0.1:{endpoint.Port}/");
        _acceptTask = AcceptLoopAsync(_shutdown.Token);
    }

    public Uri BaseUri { get; }

    public IReadOnlyList<LoopbackHttpRequest> Requests => _requests.ToArray();

    public string Url(string path) => new Uri(BaseUri, path.TrimStart('/')).AbsoluteUri;

    public void Map(
        string path,
        Func<LoopbackHttpRequest, CancellationToken, Task<LoopbackHttpResponse>> handler) =>
        _routes[path.StartsWith('/') ? path : $"/{path}"] = handler;

    public void Map(string path, LoopbackHttpResponse response) =>
        Map(path, (_, _) => Task.FromResult(response));

    public async ValueTask DisposeAsync()
    {
        _shutdown.Cancel();
        _listener.Stop();
        try
        {
            await _acceptTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }

        var connections = _connections.ToArray();
        if (connections.Length > 0)
        {
            try
            {
                await Task.WhenAll(connections).ConfigureAwait(false);
            }
            catch
            {
                // Client disconnects are part of several negative fixtures.
            }
        }

        _shutdown.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                break;
            }

            var connection = HandleClientAsync(client, cancellationToken);
            _connections.Add(connection);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                await using var stream = client.GetStream();
                var request = await ReadRequestAsync(stream, cancellationToken).ConfigureAwait(false);
                if (request is null)
                {
                    return;
                }

                _requests.Enqueue(request);

                var response = _routes.TryGetValue(request.Path, out var handler)
                    ? await handler(request, cancellationToken).ConfigureAwait(false)
                    : LoopbackHttpResponse.Text(404, "not found");
                if (response.DropConnection)
                {
                    client.Client.LingerState = new LingerOption(true, 0);
                    return;
                }

                if (response.DelayBeforeHeaders > TimeSpan.Zero)
                {
                    await Task.Delay(response.DelayBeforeHeaders, cancellationToken).ConfigureAwait(false);
                }

                await WriteResponseAsync(stream, request.Method, response, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException)
            {
                // The client may intentionally close after observing a delayed/error response.
            }
        }
    }

    private async Task<LoopbackHttpRequest?> ReadRequestAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        using var headerBuffer = new MemoryStream();
        var tail = new byte[4];
        var single = new byte[1];
        while (headerBuffer.Length < 64 * 1024)
        {
            var read = await stream.ReadAsync(single, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return null;
            }

            headerBuffer.WriteByte(single[0]);
            if (headerBuffer.Length >= 4)
            {
                var bytes = headerBuffer.GetBuffer();
                var length = (int)headerBuffer.Length;
                if (bytes[length - 4] == '\r' && bytes[length - 3] == '\n'
                    && bytes[length - 2] == '\r' && bytes[length - 1] == '\n')
                {
                    break;
                }
            }
        }

        var headerText = Encoding.ASCII.GetString(headerBuffer.ToArray());
        var lines = headerText.Split("\r\n", StringSplitOptions.None);
        var requestLine = lines[0].Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (requestLine.Length < 2)
        {
            return null;
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            var separator = line.IndexOf(':');
            if (separator > 0)
            {
                headers[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
        }

        var target = requestLine[1];
        if (!Uri.TryCreate(BaseUri, target, out var uri))
        {
            return null;
        }

        return new LoopbackHttpRequest(requestLine[0], target, uri.AbsolutePath, headers);
    }

    private static async Task WriteResponseAsync(
        NetworkStream stream,
        string method,
        LoopbackHttpResponse response,
        CancellationToken cancellationToken)
    {
        var reason = response.StatusCode switch
        {
            200 => "OK",
            206 => "Partial Content",
            302 => "Found",
            400 => "Bad Request",
            403 => "Forbidden",
            404 => "Not Found",
            410 => "Gone",
            416 => "Range Not Satisfiable",
            500 => "Internal Server Error",
            503 => "Service Unavailable",
            _ => "Response",
        };
        var headers = new StringBuilder()
            .Append("HTTP/1.1 ").Append(response.StatusCode).Append(' ').Append(reason).Append("\r\n")
            .Append("Connection: close\r\n")
            .Append("Content-Length: ").Append(response.DeclaredContentLength ?? response.Body.Length).Append("\r\n");
        if (response.Headers is not null)
        {
            foreach (var header in response.Headers)
            {
                headers.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
            }
        }

        headers.Append("\r\n");
        var headerBytes = Encoding.ASCII.GetBytes(headers.ToString());
        await stream.WriteAsync(headerBytes, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(method, "HEAD", StringComparison.OrdinalIgnoreCase) && response.Body.Length > 0)
        {
            var bytesToSend = Math.Min(response.Body.Length, response.BytesToSend ?? response.Body.Length);
            await stream.WriteAsync(response.Body.AsMemory(0, bytesToSend), cancellationToken).ConfigureAwait(false);
        }

        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
