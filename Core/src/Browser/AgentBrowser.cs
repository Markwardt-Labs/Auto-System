namespace Markwardt.AutoSystem;

/// <summary>A browser the agent drives: a Firefox of its own, visible to the user, that it controls over WebDriver BiDi.</summary>
public interface IAgentBrowser : IAsyncDisposable
{
    /// <summary>Shows a page, starting the browser when needed.</summary>
    /// <param name="url">The address.</param>
    /// <param name="newTab">Whether to use a new tab.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Open(string url, bool newTab = false, CancellationToken cancellation = default);

    /// <summary>Lists the tabs as numbered lines.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Tabs(CancellationToken cancellation = default);

    /// <summary>Reads the text of a page and numbers the things on it that can be clicked or typed into.</summary>
    /// <param name="tab">The tab number, or null for the last one used.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Read(int? tab = null, CancellationToken cancellation = default);

    /// <summary>Runs a script on a page and returns its value as text.</summary>
    /// <param name="script">A JavaScript expression.</param>
    /// <param name="tab">The tab number, or null.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Evaluate(string script, int? tab = null, CancellationToken cancellation = default);

    /// <summary>Saves a picture of a page as a PNG file that everyone can read.</summary>
    /// <param name="path">Where.</param>
    /// <param name="tab">The tab number, or null.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Screenshot(string path, int? tab = null, CancellationToken cancellation = default);

    /// <summary>Closes a tab.</summary>
    /// <param name="tab">The tab number, or null.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task CloseTab(int? tab = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="launcher">Starts the browser as the user that applications run as.</param>
/// <param name="port">The port the browser listens on, on this computer only.</param>
/// <param name="command">The browser program.</param>
public sealed class AgentBrowser(IAppLauncher launcher, int port = 9333, string command = "firefox-esr") : IAgentBrowser
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly TimeSpan startup = TimeSpan.FromSeconds(40);
    private ClientWebSocket? socket;
    private long nextId;
    private string? current;

    /// <inheritdoc />
    public async Task<string> Open(string url, bool newTab = false, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            string context = newTab ? (await Send("browsingContext.create", new() { ["type"] = "tab" }, cancellation))["context"]!.GetValue<string>() : await Context(null, cancellation);
            current = context;
            await Send("browsingContext.activate", new() { ["context"] = context }, cancellation);
            await Send("browsingContext.navigate", new() { ["context"] = context, ["url"] = url.Contains("://", StringComparison.Ordinal) || url.StartsWith("about:", StringComparison.Ordinal) || url.StartsWith("data:", StringComparison.Ordinal) ? url : "https://" + url, ["wait"] = "complete" }, cancellation);
            return await Value(context, "document.title + ' - ' + location.href", cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<string> Tabs(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            IReadOnlyList<(string Context, string Url)> tabs = await Contexts(cancellation);
            return string.Join('\n', tabs.Select((tab, index) => $"{index + 1}. {tab.Url}{(tab.Context == current ? " (current)" : "")}"));
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public Task<string> Read(int? tab = null, CancellationToken cancellation = default)
        => Evaluate(
            """
            (() => {
              const seen = [...document.querySelectorAll('a[href],button,input,select,textarea,[role=button],[role=link],[contenteditable=true],summary')]
                .filter(e => e.getClientRects().length > 0 && e.type !== 'hidden').slice(0, 200);
              const lines = seen.map((e, i) => {
                e.setAttribute('data-agent-ref', i + 1);
                const kind = e.tagName.toLowerCase() + (e.type && e.tagName === 'INPUT' ? ' ' + e.type : '');
                const label = (e.getAttribute('aria-label') || e.innerText || e.placeholder || e.name || e.title || e.alt || '').trim().replace(/\s+/g, ' ').slice(0, 80);
                const value = e.value && e.type !== 'password' && e.tagName !== 'BUTTON' ? ' = ' + String(e.value).slice(0, 60) : '';
                return '[' + (i + 1) + '] ' + kind + ' ' + label + value;
              });
              return document.title + '\n' + location.href + '\n\n' + (document.body ? document.body.innerText.slice(0, 12000) : '') + '\n\nElements:\n' + lines.join('\n');
            })()
            """,
            tab,
            cancellation);

    /// <inheritdoc />
    public async Task<string> Evaluate(string script, int? tab = null, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            return await Value(await Context(tab, cancellation), script, cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Screenshot(string path, int? tab = null, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            JsonNode result = await Send("browsingContext.captureScreenshot", new() { ["context"] = await Context(tab, cancellation) }, cancellation);
            await File.WriteAllBytesAsync(path, Convert.FromBase64String(result["data"]!.GetValue<string>()), cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task CloseTab(int? tab = null, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            await Send("browsingContext.close", new() { ["context"] = await Context(tab, cancellation) }, cancellation);
            current = null;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (socket is { State: WebSocketState.Open })
        {
            try
            {
                using CancellationTokenSource limit = new(TimeSpan.FromSeconds(2));
                await Send("session.end", [], limit.Token);
            }
            catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException or WebSocketException)
            {
            }
        }

        socket?.Dispose();
        socket = null;
    }

    private async Task Connect(CancellationToken cancellation)
    {
        if (socket is { State: WebSocketState.Open })
        {
            return;
        }

        socket?.Dispose();
        socket = null;
        current = null;
        long started = Stopwatch.GetTimestamp();
        bool launched = false;
        while (true)
        {
            ClientWebSocket fresh = new();
            try
            {
                await fresh.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/session"), cancellation);
                socket = fresh;
                break;
            }
            catch (WebSocketException exception)
            {
                fresh.Dispose();
                if (!launched)
                {
                    launched = true;
                    // A profile of its own, so that the user's browser and what it is signed in to are not touched.
                    launcher.Launch("Agent browser", "sh", ["-c", "d=\"$HOME/.auto-system-agent-browser\"; mkdir -p \"$d\"; [ -e \"$d/user.js\" ] || printf '%s\\n' 'user_pref(\"browser.shell.checkDefaultBrowser\", false);' 'user_pref(\"datareporting.policy.dataSubmissionEnabled\", false);' 'user_pref(\"ui.systemUsesDarkTheme\", 1);' > \"$d/user.js\"; exec \"$1\" --no-remote --new-instance --remote-debugging-port \"$2\" --profile \"$d\"", "sh", command, port.ToString(CultureInfo.InvariantCulture)]);
                }

                if (Stopwatch.GetElapsedTime(started) > startup)
                {
                    throw new InvalidOperationException("The browser did not start: " + exception.Message);
                }

                await Task.Delay(300, cancellation);
            }
        }

        await Send("session.new", new() { ["capabilities"] = new JsonObject() }, cancellation);
    }

    private async Task<IReadOnlyList<(string Context, string Url)>> Contexts(CancellationToken cancellation)
    {
        JsonNode tree = await Send("browsingContext.getTree", new() { ["maxDepth"] = 0 }, cancellation);
        return [.. tree["contexts"]!.AsArray().Select(node => (node!["context"]!.GetValue<string>(), node["url"]!.GetValue<string>()))];
    }

    private async Task<string> Context(int? tab, CancellationToken cancellation)
    {
        IReadOnlyList<(string Context, string Url)> tabs = await Contexts(cancellation);
        if (tabs.Count == 0)
        {
            throw new InvalidOperationException("The browser has no tab open.");
        }

        if (tab is int number)
        {
            current = number >= 1 && number <= tabs.Count ? tabs[number - 1].Context : throw new InvalidOperationException($"There is no tab {number}.");
        }
        else if (current is null || tabs.All(known => known.Context != current))
        {
            current = tabs[^1].Context;
        }

        return current;
    }

    private async Task<string> Value(string context, string script, CancellationToken cancellation)
    {
        JsonNode result = await Send("script.evaluate", new() { ["expression"] = script, ["target"] = new JsonObject { ["context"] = context }, ["awaitPromise"] = true }, cancellation);
        if (result["type"]?.GetValue<string>() == "exception")
        {
            throw new InvalidOperationException(result["exceptionDetails"]?["text"]?.GetValue<string>() ?? "The script failed.");
        }

        JsonNode? value = result["result"]?["value"];
        return value is null ? result["result"]?["type"]?.GetValue<string>() ?? string.Empty : value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : value.ToJsonString();
    }

    private async Task<JsonNode> Send(string method, JsonObject parameters, CancellationToken cancellation)
    {
        ClientWebSocket open = socket ?? throw new InvalidOperationException("The browser is not connected.");
        long id = ++nextId;
        byte[] message = Encoding.UTF8.GetBytes(new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters }.ToJsonString());
        try
        {
            await open.SendAsync(message.AsMemory(), WebSocketMessageType.Text, true, cancellation);
            byte[] buffer = new byte[65536];
            while (true)
            {
                using MemoryStream received = new();
                ValueWebSocketReceiveResult part;
                do
                {
                    part = await open.ReceiveAsync(buffer.AsMemory(), cancellation);
                    if (part.MessageType == WebSocketMessageType.Close)
                    {
                        throw new InvalidOperationException("The browser closed.");
                    }

                    received.Write(buffer, 0, part.Count);
                }
                while (!part.EndOfMessage);

                if (JsonNode.Parse(received.GetBuffer().AsSpan(0, (int)received.Length)) is JsonObject response && response["id"] is JsonNode answered && answered.GetValue<long>() == id)
                {
                    return response["type"]?.GetValue<string>() == "error"
                        ? throw new InvalidOperationException(response["message"]?.GetValue<string>() ?? "The browser refused.")
                        : response["result"] ?? new JsonObject();
                }
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or JsonException)
        {
            // A half-read answer would be taken for the next one, so the connection starts over.
            open.Dispose();
            socket = null;
            if (exception is OperationCanceledException)
            {
                throw;
            }

            throw new InvalidOperationException("The connection to the browser broke: " + exception.Message);
        }
    }
}
