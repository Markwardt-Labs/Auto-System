namespace Markwardt.AutoSystem;

/// <summary>A connection to the compositor's control socket.</summary>
public interface ICompositorClient : IAsyncDisposable
{
    /// <summary>Raised for every event the compositor pushes after <see cref="Subscribe" />.</summary>
    event Action<CompositorEvent>? EventReceived;

    /// <summary>Raised when the connection to the compositor ends.</summary>
    event Action? Disconnected;

    /// <summary>Gets a value indicating whether the client is connected.</summary>
    bool IsConnected { get; }

    /// <summary>Connects to the control socket at the given path.</summary>
    /// <param name="socketPath">The path of the Unix socket.</param>
    /// <param name="cancellation">Cancels the connection attempt.</param>
    Task Connect(string socketPath, CancellationToken cancellation = default);

    /// <summary>Asks the compositor to push events to this client.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task Subscribe(CancellationToken cancellation = default);

    /// <summary>Reads the compositor's greeting: the display names and the thumbnail folder.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task<CompositorHello> Hello(CancellationToken cancellation = default);

    /// <summary>Lists the mapped windows, front to back.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task<IReadOnlyList<WindowInfo>> ListWindows(CancellationToken cancellation = default);

    /// <summary>Lists the outputs.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task<IReadOnlyList<OutputInfo>> ListOutputs(CancellationToken cancellation = default);

    /// <summary>Reads the current mode.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task<DesktopMode> GetMode(CancellationToken cancellation = default);

    /// <summary>Switches the compositor to a mode.</summary>
    /// <param name="mode">The mode to show.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task SetMode(DesktopMode mode, CancellationToken cancellation = default);

    /// <summary>Locks or unlocks the overview. While locked, Super does nothing and the overview cannot be shown.</summary>
    /// <param name="locked">Whether to lock it.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task SetShortcutsLocked(bool locked, CancellationToken cancellation = default);

    /// <summary>Focuses a window and shows the app mode.</summary>
    /// <param name="windowId">The window to focus.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task Focus(int windowId, CancellationToken cancellation = default);

    /// <summary>Asks a window to close.</summary>
    /// <param name="windowId">The window to close.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task Close(int windowId, CancellationToken cancellation = default);

    /// <summary>Maximizes or restores a window.</summary>
    /// <param name="windowId">The window.</param>
    /// <param name="maximized">True to maximize.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task Maximize(int windowId, bool maximized, CancellationToken cancellation = default);

    /// <summary>Moves a window, restoring it first when maximized.</summary>
    /// <param name="windowId">The window.</param>
    /// <param name="x">The new x of the title bar's top-left corner.</param>
    /// <param name="y">The new y of the title bar's top-left corner.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task Move(int windowId, int x, int y, CancellationToken cancellation = default);

    /// <summary>Resizes a window's content, restoring it first when maximized.</summary>
    /// <param name="windowId">The window.</param>
    /// <param name="width">The new content width.</param>
    /// <param name="height">The new content height.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task Resize(int windowId, int width, int height, CancellationToken cancellation = default);

    /// <summary>Makes an output the primary one.</summary>
    /// <param name="output">The output name.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task SetPrimary(string output, CancellationToken cancellation = default);

    /// <summary>Changes a monitor's resolution, scale, position or rotation at once and remembers the change for the next start.</summary>
    /// <param name="output">The output name.</param>
    /// <param name="mode">The mode as 1920x1080 or 1920x1080@60, or null to keep it.</param>
    /// <param name="scale">The scale factor, or null to keep it.</param>
    /// <param name="position">The position in the layout, or null to keep it.</param>
    /// <param name="rotation">The degrees the picture is turned counter-clockwise (0, 90, 180 or 270), or null to keep it.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task SetOutput(string output, string? mode = null, double? scale = null, (int X, int Y)? position = null, int? rotation = null, CancellationToken cancellation = default);

    /// <summary>Opens the agent query box on the monitor that has the focus.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task OpenQuery(CancellationToken cancellation = default);

    /// <summary>Closes the agent query box.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task CloseQuery(CancellationToken cancellation = default);

    /// <summary>Locks the computer.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task Lock(CancellationToken cancellation = default);

    /// <summary>Tells whether the computer is locked.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task<bool> IsLocked(CancellationToken cancellation = default);

    /// <summary>Tells whether the agent query box is open.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task<bool> IsQueryOpen(CancellationToken cancellation = default);

    /// <summary>Shows a toast notification for a few seconds.</summary>
    /// <param name="title">The heading.</param>
    /// <param name="body">The text under it, or null.</param>
    /// <param name="timeoutMs">How long it stays, or 0 for the default of five seconds.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task Notify(string title, string? body, int timeoutMs = 0, CancellationToken cancellation = default);

    /// <summary>Adds a PNG to the wallpapers of an output; with several they take turns.</summary>
    /// <param name="output">The output name.</param>
    /// <param name="path">The path of a PNG image.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task AddWallpaper(string output, string path, CancellationToken cancellation = default);

    /// <summary>Removes a wallpaper of an output.</summary>
    /// <param name="output">The output name.</param>
    /// <param name="path">The path it was added with.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task RemoveWallpaper(string output, string path, CancellationToken cancellation = default);

    /// <summary>Sets the seconds between wallpaper changes for every output; 0 stops the rotation.</summary>
    /// <param name="seconds">The interval.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task SetWallpaperInterval(int seconds, CancellationToken cancellation = default);

    /// <summary>Moves every output on to its next wallpaper now.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task NextWallpaper(CancellationToken cancellation = default);

    /// <summary>Sets or clears the wallpaper of an output. The wallpaper is remembered across restarts.</summary>
    /// <param name="output">The output name.</param>
    /// <param name="path">The path of a PNG image, or null to clear the wallpaper.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task SetWallpaper(string output, string? path, CancellationToken cancellation = default);

    /// <summary>Writes a PNG screenshot of an output.</summary>
    /// <param name="path">Where to write the PNG.</param>
    /// <param name="output">The output, or null for the primary.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task Screenshot(string path, string? output = null, CancellationToken cancellation = default);

    /// <summary>Renders a fresh thumbnail of a window and returns the file it was written to.</summary>
    /// <param name="windowId">The window.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task<string> Thumbnail(int windowId, CancellationToken cancellation = default);

    /// <summary>Injects a key tap, press or release.</summary>
    /// <param name="key">A key name such as super, esc, f1 or a.</param>
    /// <param name="state">tap, press or release.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task InjectKey(string key, string state = "tap", CancellationToken cancellation = default);

    /// <summary>Moves the pointer.</summary>
    /// <param name="x">The x in the layout.</param>
    /// <param name="y">The y in the layout.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task InjectMotion(double x, double y, CancellationToken cancellation = default);

    /// <summary>Presses, releases or clicks a pointer button.</summary>
    /// <param name="button">left, right or middle.</param>
    /// <param name="state">click, press or release.</param>
    /// <param name="cancellation">Cancels the request.</param>
    Task InjectButton(string button = "left", string state = "click", CancellationToken cancellation = default);

    /// <summary>Asks the compositor to exit.</summary>
    /// <param name="cancellation">Cancels the request.</param>
    Task Quit(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class CompositorClient : ICompositorClient
{
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonObject>> pending = new();
    private readonly SemaphoreSlim writeLock = new(1, 1);
    private Socket? socket;
    private NetworkStream? stream;
    private Task? reader;
    private long nextId;

    /// <inheritdoc />
    public event Action<CompositorEvent>? EventReceived;

    /// <inheritdoc />
    public event Action? Disconnected;

    /// <inheritdoc />
    public bool IsConnected => socket?.Connected == true;

    /// <inheritdoc />
    public async Task Connect(string socketPath, CancellationToken cancellation = default)
    {
        Socket created = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await created.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellation);
        socket = created;
        stream = new NetworkStream(created, ownsSocket: false);
        reader = Task.Run(() => ReadLoop(stream));
    }

    /// <inheritdoc />
    public async Task Subscribe(CancellationToken cancellation = default)
        => await Send("subscribe", null, cancellation);

    /// <inheritdoc />
    public async Task<CompositorHello> Hello(CancellationToken cancellation = default)
    {
        JsonObject r = await Send("hello", null, cancellation);
        return new CompositorHello(
            r["wayland_display"]?.GetValue<string>() ?? string.Empty,
            r["x_display"]?.GetValue<string>(),
            r["thumb_dir"]?.GetValue<string>() ?? string.Empty,
            CompositorEvent.ParseMode(r["mode"]?.GetValue<string>()),
            r["debug_input"]?.GetValue<bool>() ?? false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WindowInfo>> ListWindows(CancellationToken cancellation = default)
    {
        JsonObject r = await Send("list_windows", null, cancellation);
        return [.. (r["windows"]?.AsArray() ?? []).Select(w => WindowInfo.From(w!.AsObject()))];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OutputInfo>> ListOutputs(CancellationToken cancellation = default)
    {
        JsonObject r = await Send("list_outputs", null, cancellation);
        return [.. (r["outputs"]?.AsArray() ?? []).Select(o => OutputInfo.From(o!.AsObject()))];
    }

    /// <inheritdoc />
    public async Task<DesktopMode> GetMode(CancellationToken cancellation = default)
        => CompositorEvent.ParseMode((await Send("get_mode", null, cancellation))["mode"]?.GetValue<string>());

    /// <inheritdoc />
    public async Task SetShortcutsLocked(bool locked, CancellationToken cancellation = default)
        => await Send("lock_shortcuts", new JsonObject { ["locked"] = locked }, cancellation);

    /// <inheritdoc />
    public async Task SetMode(DesktopMode mode, CancellationToken cancellation = default)
        => await Send("set_mode", new JsonObject { ["mode"] = mode.ToString().ToLowerInvariant() }, cancellation);

    /// <inheritdoc />
    public async Task Focus(int windowId, CancellationToken cancellation = default)
        => await Send("focus", new JsonObject { ["window"] = windowId }, cancellation);

    /// <inheritdoc />
    public async Task Close(int windowId, CancellationToken cancellation = default)
        => await Send("close", new JsonObject { ["window"] = windowId }, cancellation);

    /// <inheritdoc />
    public async Task Maximize(int windowId, bool maximized, CancellationToken cancellation = default)
        => await Send("maximize", new JsonObject { ["window"] = windowId, ["value"] = maximized }, cancellation);

    /// <inheritdoc />
    public async Task Move(int windowId, int x, int y, CancellationToken cancellation = default)
        => await Send("move", new JsonObject { ["window"] = windowId, ["x"] = x, ["y"] = y }, cancellation);

    /// <inheritdoc />
    public async Task OpenQuery(CancellationToken cancellation = default)
        => await Send("open_query", null, cancellation);

    /// <inheritdoc />
    public async Task CloseQuery(CancellationToken cancellation = default)
        => await Send("close_query", null, cancellation);

    /// <inheritdoc />
    public async Task Lock(CancellationToken cancellation = default)
        => await Send("lock", null, cancellation);

    /// <inheritdoc />
    public async Task<bool> IsLocked(CancellationToken cancellation = default)
        => (await Send("get_mode", null, cancellation))["locked"]?.GetValue<bool>() ?? false;

    /// <inheritdoc />
    public async Task<bool> IsQueryOpen(CancellationToken cancellation = default)
        => (await Send("get_mode", null, cancellation))["query_open"]?.GetValue<bool>() ?? false;

    /// <inheritdoc />
    public async Task Notify(string title, string? body, int timeoutMs = 0, CancellationToken cancellation = default)
        => await Send("notify", new JsonObject { ["title"] = title, ["body"] = body, ["timeout_ms"] = timeoutMs }, cancellation);

    /// <inheritdoc />
    public async Task AddWallpaper(string output, string path, CancellationToken cancellation = default)
        => await Send("add_wallpaper", new JsonObject { ["output"] = output, ["path"] = path }, cancellation);

    /// <inheritdoc />
    public async Task RemoveWallpaper(string output, string path, CancellationToken cancellation = default)
        => await Send("remove_wallpaper", new JsonObject { ["output"] = output, ["path"] = path }, cancellation);

    /// <inheritdoc />
    public async Task SetWallpaperInterval(int seconds, CancellationToken cancellation = default)
        => await Send("set_wallpaper_interval", new JsonObject { ["seconds"] = seconds }, cancellation);

    /// <inheritdoc />
    public async Task NextWallpaper(CancellationToken cancellation = default)
        => await Send("next_wallpaper", null, cancellation);

    /// <inheritdoc />
    public async Task SetWallpaper(string output, string? path, CancellationToken cancellation = default)
        => await Send("set_wallpaper", new JsonObject { ["output"] = output, ["path"] = path }, cancellation);

    /// <inheritdoc />
    public async Task Resize(int windowId, int width, int height, CancellationToken cancellation = default)
        => await Send("resize", new JsonObject { ["window"] = windowId, ["width"] = width, ["height"] = height }, cancellation);

    /// <inheritdoc />
    public async Task SetPrimary(string output, CancellationToken cancellation = default)
        => await Send("set_primary", new JsonObject { ["output"] = output }, cancellation);

    /// <inheritdoc />
    public async Task SetOutput(string output, string? mode = null, double? scale = null, (int X, int Y)? position = null, int? rotation = null, CancellationToken cancellation = default)
    {
        JsonObject arguments = new() { ["output"] = output };
        if (mode is not null)
        {
            arguments["mode"] = mode;
        }

        if (scale is not null)
        {
            arguments["scale"] = scale;
        }

        if (position is (int x, int y))
        {
            arguments["x"] = x;
            arguments["y"] = y;
        }

        if (rotation is not null)
        {
            arguments["rotation"] = rotation;
        }

        await Send("set_output", arguments, cancellation);
    }

    /// <inheritdoc />
    public async Task Screenshot(string path, string? output = null, CancellationToken cancellation = default)
    {
        JsonObject args = new() { ["path"] = path };
        if (output is not null)
        {
            args["output"] = output;
        }

        await Send("screenshot", args, cancellation);
    }

    /// <inheritdoc />
    public async Task<string> Thumbnail(int windowId, CancellationToken cancellation = default)
        => (await Send("thumbnail", new JsonObject { ["window"] = windowId }, cancellation))["path"]?.GetValue<string>() ?? string.Empty;

    /// <inheritdoc />
    public async Task InjectKey(string key, string state = "tap", CancellationToken cancellation = default)
        => await Send("inject_key", new JsonObject { ["key"] = key, ["state"] = state }, cancellation);

    /// <inheritdoc />
    public async Task InjectMotion(double x, double y, CancellationToken cancellation = default)
        => await Send("inject_motion", new JsonObject { ["x"] = x, ["y"] = y }, cancellation);

    /// <inheritdoc />
    public async Task InjectButton(string button = "left", string state = "click", CancellationToken cancellation = default)
        => await Send("inject_button", new JsonObject { ["button"] = button, ["state"] = state }, cancellation);

    /// <inheritdoc />
    public async Task Quit(CancellationToken cancellation = default)
        => await Send("quit", null, cancellation);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Socket? current = socket;
        socket = null;
        if (current is not null)
        {
            try
            {
                current.Shutdown(SocketShutdown.Both);
            }
            catch (SocketException)
            {
            }

            current.Dispose();
        }

        if (reader is not null)
        {
            await reader;
        }

        writeLock.Dispose();
    }

    private async Task<JsonObject> Send(string command, JsonObject? arguments, CancellationToken cancellation)
    {
        if (stream is null)
        {
            throw new InvalidOperationException("The client is not connected.");
        }

        long id = Interlocked.Increment(ref nextId);
        JsonObject request = arguments ?? [];
        request["cmd"] = command;
        request["id"] = id;
        TaskCompletionSource<JsonObject> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = completion;
        byte[] line = Encoding.UTF8.GetBytes(request.ToJsonString() + "\n");
        await writeLock.WaitAsync(cancellation);
        try
        {
            await stream.WriteAsync(line, cancellation);
        }
        finally
        {
            writeLock.Release();
        }

        using CancellationTokenRegistration registration = cancellation.Register(() => completion.TrySetCanceled(cancellation));
        JsonObject response = await completion.Task;
        pending.TryRemove(id, out _);
        if (response["ok"]?.GetValue<bool>() != true)
        {
            throw new CompositorException(response["error"]?.GetValue<string>() ?? "The compositor refused the command.");
        }

        return response;
    }

    private async Task ReadLoop(NetworkStream input)
    {
        using StreamReader lines = new(input, Encoding.UTF8);
        try
        {
            while (await lines.ReadLineAsync() is string line)
            {
                if (JsonNode.Parse(line) is not JsonObject json)
                {
                    continue;
                }

                if (json["id"] is JsonNode idNode && pending.TryGetValue(idNode.GetValue<long>(), out TaskCompletionSource<JsonObject>? completion))
                {
                    completion.TrySetResult(json);
                }
                else if (CompositorEvent.From(json) is CompositorEvent compositorEvent)
                {
                    EventReceived?.Invoke(compositorEvent);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException)
        {
        }

        foreach (TaskCompletionSource<JsonObject> waiting in pending.Values)
        {
            waiting.TrySetException(new IOException("The compositor connection closed."));
        }

        Disconnected?.Invoke();
    }
}
