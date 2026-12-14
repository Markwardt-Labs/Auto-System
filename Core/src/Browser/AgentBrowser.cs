namespace Markwardt.AutoSystem;

/// <summary>A browser the agent drives: a Firefox of its own, visible to the user, that it controls over WebDriver BiDi. Every caller, named by
/// <c>owner</c>, has a current tab of its own, so that sessions that work at the same time do not take each other's pages.</summary>
public interface IAgentBrowser : IAsyncDisposable
{
    /// <summary>Shows a page, starting the browser when needed.</summary>
    /// <param name="url">The address.</param>
    /// <param name="newTab">Whether to use a new tab.</param>
    /// <param name="owner">Who is calling, such as a session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Open(string url, bool newTab = false, string owner = "", CancellationToken cancellation = default);

    /// <summary>Lists the tabs as numbered lines.</summary>
    /// <param name="owner">Who is calling, such as a session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Tabs(string owner = "", CancellationToken cancellation = default);

    /// <summary>Reads the text of a page and numbers the things on it that can be clicked or typed into.</summary>
    /// <param name="tab">The tab number, or null for the last one the caller used.</param>
    /// <param name="owner">Who is calling, such as a session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Read(int? tab = null, string owner = "", CancellationToken cancellation = default);

    /// <summary>Runs a script on a page and returns its value as text.</summary>
    /// <param name="script">A JavaScript expression.</param>
    /// <param name="tab">The tab number, or null.</param>
    /// <param name="owner">Who is calling, such as a session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Evaluate(string script, int? tab = null, string owner = "", CancellationToken cancellation = default);

    /// <summary>Saves a picture of a page as a PNG file that everyone can read.</summary>
    /// <param name="path">Where.</param>
    /// <param name="tab">The tab number, or null.</param>
    /// <param name="owner">Who is calling, such as a session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Screenshot(string path, int? tab = null, string owner = "", CancellationToken cancellation = default);

    /// <summary>Closes a tab.</summary>
    /// <param name="tab">The tab number, or null.</param>
    /// <param name="owner">Who is calling, such as a session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task CloseTab(int? tab = null, string owner = "", CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="launcher">Starts the browser as the user that applications run as.</param>
/// <param name="port">The port the browser listens on, on this computer only.</param>
/// <param name="command">The browser program.</param>
/// <param name="limit">How long the browser may take over one command, a minute when null.</param>
public sealed class AgentBrowser(IAppLauncher launcher, int port = 9333, string command = "firefox-esr", TimeSpan? limit = null) : IAgentBrowser
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly TimeSpan startup = TimeSpan.FromSeconds(40);
    private readonly TimeSpan answer = limit ?? TimeSpan.FromSeconds(60);
    private readonly Dictionary<string, string> current = [];
    private ClientWebSocket? socket;
    private Task<JsonNode?>? receiving;
    private long nextId;

    /// <inheritdoc />
    public async Task<string> Open(string url, bool newTab = false, string owner = "", CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            string? context = newTab ? null : Own(await Contexts(cancellation), owner);
            context ??= (await Send("browsingContext.create", new() { ["type"] = "tab" }, cancellation))["context"]!.GetValue<string>();
            current[owner] = context;
            await Send("browsingContext.activate", new() { ["context"] = context }, cancellation);
            string address = url.Contains("://", StringComparison.Ordinal) || url.StartsWith("about:", StringComparison.Ordinal) || url.StartsWith("data:", StringComparison.Ordinal) ? url : "https://" + url;
            await Send("browsingContext.navigate", new() { ["context"] = context, ["url"] = address, ["wait"] = "complete" }, cancellation);
            return await Value(context, "document.title + ' - ' + location.href", cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<string> Tabs(string owner = "", CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            IReadOnlyList<(string Context, string Url)> tabs = await Contexts(cancellation);
            string? own = current.GetValueOrDefault(owner);
            return string.Join('\n', tabs.Select((tab, index) => $"{index + 1}. {tab.Url}{(tab.Context == own ? " (current)" : "")}"));
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public Task<string> Read(int? tab = null, string owner = "", CancellationToken cancellation = default)
        => Evaluate(
            """
            (() => {
              document.querySelectorAll('[data-agent-ref]').forEach(e => e.removeAttribute('data-agent-ref'));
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
            owner,
            cancellation);

    /// <inheritdoc />
    public async Task<string> Evaluate(string script, int? tab = null, string owner = "", CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            return await Value(await Context(tab, owner, cancellation), script, cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Screenshot(string path, int? tab = null, string owner = "", CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            JsonNode result = await Send("browsingContext.captureScreenshot", new() { ["context"] = await Context(tab, owner, cancellation) }, cancellation);
            await File.WriteAllBytesAsync(path, Convert.FromBase64String(result["data"]!.GetValue<string>()), cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task CloseTab(int? tab = null, string owner = "", CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await Connect(cancellation);
            await Send("browsingContext.close", new() { ["context"] = await Context(tab, owner, cancellation) }, cancellation);
            current.Remove(owner);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // The browser goes on running and lets nobody else in while this session lasts.
        if (await gate.WaitAsync(TimeSpan.FromSeconds(5)))
        {
            try
            {
                if (socket is { State: WebSocketState.Open })
                {
                    using CancellationTokenSource ending = new(TimeSpan.FromSeconds(2));
                    await Send("session.end", [], ending.Token);
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException or WebSocketException)
            {
            }
            finally
            {
                Drop();
                gate.Release();
            }
        }
    }

    private async Task Connect(CancellationToken cancellation)
    {
        if (socket is { State: WebSocketState.Open })
        {
            return;
        }

        Drop();
        long started = Stopwatch.GetTimestamp();
        bool launched = false;
        bool restarted = false;
        while (true)
        {
            ClientWebSocket fresh = new();
            try
            {
                await fresh.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/session"), cancellation);
            }
            catch (WebSocketException exception)
            {
                fresh.Dispose();
                if (!launched)
                {
                    launched = true;
                    Launch(false);
                }

                if (Stopwatch.GetElapsedTime(started) > startup)
                {
                    throw new InvalidOperationException("The browser did not start: " + exception.Message);
                }

                await Task.Delay(300, cancellation);
                continue;
            }

            socket = fresh;
            try
            {
                await Send("session.new", new() { ["capabilities"] = new JsonObject() }, cancellation);
                return;
            }
            catch (InvalidOperationException) when (!restarted || Stopwatch.GetElapsedTime(started) <= startup)
            {
                // A browser allows one session and keeps it when its connection is lost, such as when this program was killed. Nothing can
                // take that session up again, so the browser is started anew.
                Drop();
                if (!restarted)
                {
                    restarted = true;
                    launched = true;
                    started = Stopwatch.GetTimestamp();
                    Launch(true);
                }

                await Task.Delay(300, cancellation);
            }
            catch
            {
                // A connection without a session is of no use to a later call.
                Drop();
                throw;
            }
        }
    }

    // A profile of its own, so that the user's browser and what it is signed in to are not touched.
    private void Launch(bool restart)
        => launcher.Launch("Agent browser", "sh", ["-c", "d=\"$HOME/.auto-system-agent-browser\"; mkdir -p \"$d\"; [ -e \"$d/user.js\" ] || printf '%s\\n' 'user_pref(\"browser.shell.checkDefaultBrowser\", false);' 'user_pref(\"datareporting.policy.dataSubmissionEnabled\", false);' 'user_pref(\"ui.systemUsesDarkTheme\", 1);' > \"$d/user.js\"; if [ \"$3\" = restart ]; then r='--profile [^ ]*[.]auto-system-agent-browser'; pkill -f -- \"$r\"; n=0; while pgrep -f -- \"$r\" >/dev/null && [ $n -lt 50 ]; do sleep 0.2; n=$((n+1)); done; pkill -9 -f -- \"$r\"; fi; exec \"$1\" --no-remote --new-instance --remote-debugging-port \"$2\" --profile \"$d\"", "sh", command, port.ToString(CultureInfo.InvariantCulture), restart ? "restart" : "start"]);

    private void Drop()
    {
        socket?.Dispose();
        socket = null;
        // A receive that is still waiting fails now and nobody else looks at it.
        _ = receiving?.ContinueWith(finished => finished.Exception, TaskScheduler.Default);
        receiving = null;
    }

    private async Task<IReadOnlyList<(string Context, string Url)>> Contexts(CancellationToken cancellation)
    {
        JsonNode tree = await Send("browsingContext.getTree", new() { ["maxDepth"] = 0 }, cancellation);
        return [.. tree["contexts"]!.AsArray().Select(node => (node!["context"]!.GetValue<string>(), node["url"]!.GetValue<string>()))];
    }

    // The caller's own tab, else the last one that nobody else uses, which it takes.
    private string? Own(IReadOnlyList<(string Context, string Url)> tabs, string owner)
    {
        if (current.TryGetValue(owner, out string? own) && tabs.Any(tab => tab.Context == own))
        {
            return own;
        }

        current.Remove(owner);
        return tabs.LastOrDefault(tab => !current.ContainsValue(tab.Context)).Context;
    }

    private async Task<string> Context(int? tab, string owner, CancellationToken cancellation)
    {
        IReadOnlyList<(string Context, string Url)> tabs = await Contexts(cancellation);
        if (tabs.Count == 0)
        {
            throw new InvalidOperationException("The browser has no tab open.");
        }

        if (tab is int number)
        {
            return current[owner] = number >= 1 && number <= tabs.Count ? tabs[number - 1].Context : throw new InvalidOperationException($"There is no tab {number}.");
        }

        return current[owner] = Own(tabs, owner) ?? throw new InvalidOperationException("You have no tab of your own; open a page or give a tab number.");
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

    // Giving up a command leaves the connection and with it the session as they are: the receive goes on and the next command reads past
    // the late answer. Cancelling the receive itself would break the socket, and the browser would have to be started anew.
    private async Task<JsonNode> Send(string method, JsonObject parameters, CancellationToken cancellation)
    {
        ClientWebSocket open = socket ?? throw new InvalidOperationException("The browser is not connected.");
        long id = ++nextId;
        byte[] message = Encoding.UTF8.GetBytes(new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters }.ToJsonString());
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        waiting.CancelAfter(answer);
        try
        {
            waiting.Token.ThrowIfCancellationRequested();
            await open.SendAsync(message.AsMemory(), WebSocketMessageType.Text, true, CancellationToken.None);
            while (true)
            {
                receiving ??= Receive(open);
                JsonNode? received = await receiving.WaitAsync(waiting.Token);
                receiving = null;
                if (received is JsonObject response && response["id"] is JsonNode answered && answered.GetValue<long>() == id)
                {
                    if (response["type"]?.GetValue<string>() != "error")
                    {
                        return response["result"] ?? new JsonObject();
                    }

                    if (response["error"]?.GetValue<string>() == "invalid session id")
                    {
                        Drop();
                    }

                    throw new InvalidOperationException(response["message"]?.GetValue<string>() ?? "The browser refused.");
                }
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested && waiting.IsCancellationRequested)
        {
            throw new InvalidOperationException($"The browser did not finish within {answer.TotalSeconds:0} seconds; read the page to see what is there.");
        }
        catch (Exception exception) when (exception is WebSocketException or JsonException or IOException)
        {
            Drop();
            throw new InvalidOperationException("The connection to the browser broke: " + exception.Message);
        }
    }

    private async Task<JsonNode?> Receive(ClientWebSocket open)
    {
        byte[] buffer = new byte[65536];
        using MemoryStream received = new();
        ValueWebSocketReceiveResult part;
        do
        {
            part = await open.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
            if (part.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException("The browser closed.");
            }

            received.Write(buffer, 0, part.Count);
        }
        while (!part.EndOfMessage);

        return JsonNode.Parse(received.GetBuffer().AsSpan(0, (int)received.Length));
    }
}
