namespace Markwardt.AutoSystem.Remote;

/// <summary>Serves the page and its requests over HTTPS.</summary>
internal interface IRemoteServer
{
    /// <summary>Serves until cancelled.</summary>
    /// <param name="address">The address to listen on.</param>
    /// <param name="port">The port.</param>
    /// <param name="listening">Told the port once requests are accepted.</param>
    /// <param name="cancellation">Stops the server.</param>
    Task Serve(IPAddress address, int port, Action<int>? listening = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="api">Handles the requests.</param>
/// <param name="certificates">The certificate to serve with.</param>
internal sealed class RemoteServer(IRemoteApi api, ICertificateStore certificates) : IRemoteServer
{
    /// <inheritdoc />
    public async Task Serve(IPAddress address, int port, Action<int>? listening = null, CancellationToken cancellation = default)
    {
        using X509Certificate2 certificate = certificates.Get();
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.UseKestrelHttpsConfiguration();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = 100_000;
            options.Listen(address, port, listen => listen.UseHttps(certificate));
        });
        await using WebApplication application = builder.Build();
        string page = Page();
        application.Run(async context => await Answer(context, page));
        await application.StartAsync(cancellation);
        listening?.Invoke(new Uri(application.Urls.First()).Port);
        try
        {
            await Task.Delay(Timeout.Infinite, cancellation);
        }
        catch (OperationCanceledException)
        {
        }

        await application.StopAsync(CancellationToken.None);
    }

    private async Task Answer(HttpContext context, string page)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "DENY";
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; form-action 'self'";
        string path = context.Request.Path.Value ?? "/";
        if (path == "/")
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync(page, context.RequestAborted);
            return;
        }

        RemoteReply reply = new() { Status = 404, Body = new JsonObject { ["error"] = "There is nothing here." } };
        if (path.StartsWith("/api/", StringComparison.Ordinal))
        {
            string? token = context.Request.Headers.Authorization.ToString() is { Length: > 7 } header && header.StartsWith("Bearer ", StringComparison.Ordinal) ? header[7..] : null;
            JsonObject? body = null;
            try
            {
                if (context.Request.Method == "POST" && context.Request.HasJsonContentType())
                {
                    body = await JsonNode.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted) as JsonObject;
                }

                reply = await api.Handle(context.Request.Method, path[5..], token, body, context.RequestAborted);
            }
            catch (JsonException)
            {
                reply = new() { Status = 400, Body = new JsonObject { ["error"] = "The request is not JSON." } };
            }
        }

        context.Response.StatusCode = reply.Status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(reply.Body.ToJsonString(), context.RequestAborted);
    }

    private string Page()
    {
        using Stream stream = typeof(RemoteServer).Assembly.GetManifestResourceStream("page.html")!;
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
