namespace Markwardt.AutoSystem.Tests;

/// <summary>Answers as Firefox does over WebDriver BiDi: one session at a time, which outlives the connection it was made on.</summary>
internal sealed class FakeBrowserServer : IDisposable
{
    /// <summary>Starts listening on a free port.</summary>
    public FakeBrowserServer()
    {
        using (TcpListener free = new(IPAddress.Loopback, 0))
        {
            free.Start();
            Port = ((IPEndPoint)free.LocalEndpoint).Port;
        }

        listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        listener.Start();
        _ = Accept();
    }

    private readonly HttpListener listener = new();
    private readonly Lock gate = new();
    private int nextTab = 1;

    /// <summary>Gets the port it listens on.</summary>
    public int Port { get; }

    /// <summary>Gets or sets a value indicating whether there is a session.</summary>
    public bool Active { get; set; }

    /// <summary>Gets how many sessions were made.</summary>
    public int SessionsMade { get; private set; }

    /// <summary>Gets the tabs.</summary>
    public List<string> Tabs { get; } = ["tab0"];

    /// <summary>Gets what was asked, in order.</summary>
    public ConcurrentQueue<(string Method, JsonObject Parameters)> Commands { get; } = new();

    /// <summary>Forgets the session and the tabs, as a browser that is started again does.</summary>
    public void Restart()
    {
        lock (gate)
        {
            Active = false;
            Tabs.Clear();
            Tabs.Add("tab0");
        }
    }

    /// <inheritdoc />
    public void Dispose()
        => listener.Close();

    private async Task Accept()
    {
        try
        {
            while (true)
            {
                HttpListenerContext context = await listener.GetContextAsync();
                _ = Serve(context);
            }
        }
        catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
        {
        }
    }

    private async Task Serve(HttpListenerContext context)
    {
        try
        {
            WebSocket socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
            byte[] buffer = new byte[65536];
            while (socket.State == WebSocketState.Open)
            {
                WebSocketReceiveResult part = await socket.ReceiveAsync(buffer, CancellationToken.None);
                if (part.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                JsonNode request = JsonNode.Parse(buffer.AsSpan(0, part.Count))!;
                if (Answer(request["method"]!.GetValue<string>(), request["params"]!.AsObject()) is JsonObject answer)
                {
                    answer["id"] = request["id"]!.GetValue<long>();
                    await socket.SendAsync(Encoding.UTF8.GetBytes(answer.ToJsonString()), WebSocketMessageType.Text, true, CancellationToken.None);
                }
            }
        }
        catch (Exception exception) when (exception is WebSocketException or HttpListenerException or ObjectDisposedException)
        {
        }
    }

    // Null leaves the command unanswered, as a page that never finishes loading does.
    private JsonObject? Answer(string method, JsonObject parameters)
    {
        lock (gate)
        {
            Commands.Enqueue((method, (JsonObject)parameters.DeepClone()));
            JsonObject result = [];
            switch (method)
            {
                case "session.new" when Active:
                    return new() { ["type"] = "error", ["error"] = "session not created", ["message"] = "Maximum number of active sessions" };
                case "session.new":
                    Active = true;
                    result["sessionId"] = $"s{++SessionsMade}";
                    break;
                case "session.end":
                    Active = false;
                    break;
                case "browsingContext.getTree":
                    result["contexts"] = new JsonArray([.. Tabs.Select(tab => (JsonNode)new JsonObject { ["context"] = tab, ["url"] = "about:" + tab })]);
                    break;
                case "browsingContext.create":
                    Tabs.Add($"tab{nextTab}");
                    result["context"] = $"tab{nextTab++}";
                    break;
                case "browsingContext.navigate" when parameters["url"]!.GetValue<string>().Contains("never", StringComparison.Ordinal):
                    return null;
                case "script.evaluate":
                    result["type"] = "success";
                    result["result"] = new JsonObject { ["type"] = "string", ["value"] = parameters["target"]!["context"]!.GetValue<string>() };
                    break;
            }

            return new() { ["type"] = "success", ["result"] = result };
        }
    }
}
