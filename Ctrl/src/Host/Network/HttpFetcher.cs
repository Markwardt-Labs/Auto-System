namespace Markwardt.ControlScript;

/// <summary>
/// Sends HTTP requests under the runtime's network policy: limited redirects that drop credentials across origins and never leave HTTPS, no connections to local or private addresses unless allowed, and capped bodies.
/// </summary>
internal interface IHttpFetcher
{
    /// <summary>
    /// Sends a request and follows redirects.
    /// </summary>
    /// <param name="spec">The request.</param>
    /// <param name="openBody">Called with the final status; when it returns a stream the body of the response is written there instead of being buffered.</param>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>The response.</returns>
    /// <exception cref="ScriptException">A <c>NetworkError</c> for a connection failure, timeout, TLS error, refused address or redirect, or an oversized body.</exception>
    ValueTask<HttpResult> Send(HttpRequestSpec spec, Func<int, Stream?>? openBody = null, CancellationToken cancellation = default);
}

/// <summary>
/// The default fetcher on <see cref="HttpClient"/>.
/// </summary>
/// <param name="policy">The address policy.</param>
internal sealed class HttpFetcher(IAddressPolicy policy) : IHttpFetcher
{
    private readonly int maximumRedirects = 5;
    private readonly string[] credentialHeaders = ["authorization", "cookie", "proxy-authorization"];

    private async ValueTask<Stream> Connect(SocketsHttpConnectionContext context, bool allowLocal, CancellationToken cancellation = default)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellation);
        if (!allowLocal)
        {
            IPAddress[] publicAddresses = [.. addresses.Where(policy.IsPublic)];
            if (publicAddresses.Length == 0 && addresses.Length > 0)
            {
                throw ScriptException.NetworkError($"Refused to connect to '{context.DnsEndPoint.Host}': it is a loopback, link-local or private address (pass allowLocal: true to allow it)");
            }

            addresses = publicAddresses;
        }

        Socket socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellation);
            return new NetworkStream(socket, true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private bool SameOrigin(Uri left, Uri right)
        => left.Scheme == right.Scheme && string.Equals(left.Host, right.Host, StringComparison.OrdinalIgnoreCase) && left.Port == right.Port;

    private HttpRequestMessage Build(string method, Uri url, IReadOnlyDictionary<string, string> headers, ReadOnlyMemory<byte>? body, string? contentType)
    {
        HttpRequestMessage request = new(new System.Net.Http.HttpMethod(method), url);
        if (body is ReadOnlyMemory<byte> content)
        {
            request.Content = new ReadOnlyMemoryContent(content);
            if (contentType is not null)
            {
                request.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
            }
        }

        foreach (KeyValuePair<string, string> header in headers)
        {
            if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value))
            {
                request.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return request;
    }

    private Dictionary<string, string> ReadHeaders(HttpResponseMessage response)
    {
        Dictionary<string, string> headers = new(StringComparer.Ordinal);
        foreach (IEnumerable<KeyValuePair<string, IEnumerable<string>>> group in new[] { response.Headers, (IEnumerable<KeyValuePair<string, IEnumerable<string>>>)response.Content.Headers })
        {
            foreach (KeyValuePair<string, IEnumerable<string>> header in group)
            {
                headers[header.Key.ToLowerInvariant()] = string.Join(", ", header.Value);
            }
        }

        return headers;
    }

    private async ValueTask<ReadOnlyMemory<byte>> ReadBody(HttpResponseMessage response, Stream? destination, long maximum, CancellationToken cancellation = default)
    {
        if (response.Content.Headers.ContentLength is long length && length > maximum)
        {
            throw ScriptException.NetworkError($"The response is {length} bytes, more than the maximum of {maximum}");
        }

        await using Stream source = await response.Content.ReadAsStreamAsync(cancellation);
        using MemoryStream buffer = new();
        Stream target = destination ?? buffer;
        byte[] chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(chunk, cancellation)) > 0)
        {
            total += read;
            if (total > maximum)
            {
                throw ScriptException.NetworkError($"The response is larger than the maximum of {maximum} bytes");
            }

            await target.WriteAsync(chunk.AsMemory(0, read), cancellation);
        }

        return destination is null ? buffer.ToArray() : ReadOnlyMemory<byte>.Empty;
    }

    /// <inheritdoc />
    public async ValueTask<HttpResult> Send(HttpRequestSpec spec, Func<int, Stream?>? openBody = null, CancellationToken cancellation = default)
    {
        using SocketsHttpHandler handler = new()
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectCallback = (context, token) => Connect(context, spec.AllowLocal, token),
        };
        using HttpClient client = new(handler, false) { Timeout = Timeout.InfiniteTimeSpan };
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        if (spec.Timeout is TimeSpan timeout)
        {
            limit.CancelAfter(timeout);
        }

        try
        {
            return await Exchange(client, spec, openBody, limit.Token);
        }
        catch (HttpRequestException exception) when (exception.InnerException is ScriptException inner)
        {
            throw inner;
        }
        catch (HttpRequestException exception)
        {
            throw ScriptException.NetworkError($"The request to '{spec.Url.Host}' failed: {exception.InnerException?.Message ?? exception.Message}");
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw ScriptException.NetworkError($"The request to '{spec.Url.Host}' timed out after {spec.Timeout}");
        }
        catch (SocketException exception)
        {
            throw ScriptException.NetworkError($"The request to '{spec.Url.Host}' failed: {exception.Message}");
        }
    }

    private async ValueTask<HttpResult> Exchange(HttpClient client, HttpRequestSpec spec, Func<int, Stream?>? openBody, CancellationToken cancellation = default)
    {
        if (spec.Url.Scheme is not ("http" or "https"))
        {
            throw ScriptException.NetworkError($"Only http and https URLs are supported, not '{spec.Url.Scheme}'");
        }

        Uri current = spec.Url;
        string method = spec.Method;
        ReadOnlyMemory<byte>? body = spec.Body;
        string? contentType = spec.ContentType;
        Dictionary<string, string> headers = new(spec.Headers, StringComparer.OrdinalIgnoreCase);
        for (int hop = 0; ; hop++)
        {
            using HttpRequestMessage request = Build(method, current, headers, body, contentType);
            using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
            int status = (int)response.StatusCode;
            if (status is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is Uri location)
            {
                if (hop >= maximumRedirects)
                {
                    throw ScriptException.NetworkError($"The request to '{spec.Url.Host}' was redirected more than {maximumRedirects} times");
                }

                Uri next = location.IsAbsoluteUri ? location : new Uri(current, location);
                if (next.Scheme is not ("http" or "https"))
                {
                    throw ScriptException.NetworkError($"Refused to follow a redirect to '{next.Scheme}'");
                }

                if (current.Scheme == "https" && next.Scheme == "http")
                {
                    throw ScriptException.NetworkError($"Refused to follow a redirect from https to http ('{next}')");
                }

                if (!SameOrigin(current, next))
                {
                    foreach (string name in headers.Keys.Where(key => credentialHeaders.Contains(key, StringComparer.OrdinalIgnoreCase)).ToList())
                    {
                        headers.Remove(name);
                    }
                }

                if (status == 303 || (status is 301 or 302 && method == "POST"))
                {
                    method = method == "HEAD" ? "HEAD" : "GET";
                    body = null;
                    contentType = null;
                }

                current = next;
                continue;
            }

            Stream? destination = openBody?.Invoke(status);
            ReadOnlyMemory<byte> content = await ReadBody(response, destination, spec.MaximumBytes, cancellation);
            return new HttpResult { Status = status, Headers = ReadHeaders(response), Body = content };
        }
    }
}
