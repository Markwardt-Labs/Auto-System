namespace Markwardt.ControlScript;

/// <summary>
/// The desktop backend of an Auto System session: the compositor owns every window, so it lists, controls and captures them, injects input and grabs hotkeys over its control socket.
/// </summary>
/// <param name="link">The compositor connection.</param>
/// <param name="keys">Maps keys, modifiers and buttons to compositor names.</param>
internal sealed class AutoSystemBackend(ICompositorLink link, ICompositorKeys keys) : IDesktopBackend
{
    private readonly TimeSpan clickGap = TimeSpan.FromMilliseconds(40);

    /// <inheritdoc />
    public string Name => "Auto System compositor";

    /// <inheritdoc />
    public IReadOnlySet<string> Capabilities { get; } = new HashSet<string>(["ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys"], StringComparer.Ordinal);

    private async ValueTask<List<DesktopDisplayInfo>> ReadDisplays(CancellationToken cancellation)
    {
        JsonObject reply = await link.Call("list_outputs", null, cancellation);
        List<DesktopDisplayInfo> displays = [];
        foreach (JsonNode? item in reply["outputs"]?.AsArray() ?? [])
        {
            if (item is JsonObject output)
            {
                displays.Add(new DesktopDisplayInfo
                {
                    Name = output["name"]?.GetValue<string>() ?? string.Empty,
                    X = output["x"]?.GetValue<int>() ?? 0,
                    Y = output["y"]?.GetValue<int>() ?? 0,
                    Width = output["width"]?.GetValue<int>() ?? 0,
                    Height = output["height"]?.GetValue<int>() ?? 0,
                    Scale = output["scale"]?.GetValue<double>() ?? 1,
                    IsPrimary = output["primary"]?.GetValue<bool>() ?? false,
                });
            }
        }

        return displays;
    }

    private async ValueTask<List<DesktopWindowInfo>> ReadWindows(CancellationToken cancellation)
    {
        JsonObject reply = await link.Call("list_windows", null, cancellation);
        List<DesktopWindowInfo> windows = [];
        foreach (JsonNode? item in reply["windows"]?.AsArray() ?? [])
        {
            if (item is JsonObject window && window["role"]?.GetValue<string>() == "normal")
            {
                windows.Add(new DesktopWindowInfo
                {
                    Identifier = (window["id"]?.GetValue<long>() ?? 0).ToString(CultureInfo.InvariantCulture),
                    Title = window["title"]?.GetValue<string>() ?? string.Empty,
                    ApplicationName = window["app_id"]?.GetValue<string>() ?? string.Empty,
                    ProcessId = window["pid"]?.GetValue<int>() ?? 0,
                    X = window["x"]?.GetValue<int>() ?? 0,
                    Y = window["y"]?.GetValue<int>() ?? 0,
                    Width = window["width"]?.GetValue<int>() ?? 0,
                    Height = window["height"]?.GetValue<int>() ?? 0,
                    IsFocused = window["focused"]?.GetValue<bool>() ?? false,
                    IsMaximized = window["maximized"]?.GetValue<bool>() ?? false,
                });
            }
        }

        return windows;
    }

    private long Identifier(string window)
        => long.TryParse(window, NumberStyles.None, CultureInfo.InvariantCulture, out long identifier) ? identifier : throw ScriptException.ValueError($"'{window}' is not a window identifier");

    private async ValueTask Command(string command, string window, CancellationToken cancellation, params (string Name, object? Value)[] more)
    {
        Dictionary<string, object?> arguments = new() { ["window"] = Identifier(window) };
        foreach ((string name, object? value) in more)
        {
            arguments[name] = value;
        }

        await link.Call(command, arguments, cancellation);
    }

    private async ValueTask Tap(string key, CancellationToken cancellation)
        => await link.Call("inject_key", new Dictionary<string, object?> { ["key"] = key, ["state"] = "tap" }, cancellation);

    private async ValueTask<string> Capture(string output, CancellationToken cancellation)
    {
        string path = Path.Combine(Path.GetTempPath(), $"ctrl-shot-{Guid.NewGuid():N}.png");
        await link.Call("screenshot", new Dictionary<string, object?> { ["output"] = output, ["path"] = path }, cancellation);
        return path;
    }

    /// <inheritdoc />
    public string? Reason(string capability)
        => Capabilities.Contains(capability) ? null : "the compositor does not provide it";

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DesktopDisplayInfo>> Displays(CancellationToken cancellation = default)
        => await ReadDisplays(cancellation);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DesktopWindowInfo>> Windows(CancellationToken cancellation = default)
        => await ReadWindows(cancellation);

    /// <inheritdoc />
    public async ValueTask Focus(string window, CancellationToken cancellation = default)
        => await Command("focus", window, cancellation);

    /// <inheritdoc />
    public async ValueTask Close(string window, CancellationToken cancellation = default)
        => await Command("close", window, cancellation);

    /// <inheritdoc />
    public ValueTask Minimize(string window, CancellationToken cancellation = default)
        => throw ScriptException.UnsupportedError("The compositor has no per-window minimize: windows are hidden by the overview and desktop modes", MapValue.Of([new("Capability", "ControlWindows")]));

    /// <inheritdoc />
    public async ValueTask Maximize(string window, CancellationToken cancellation = default)
        => await Command("maximize", window, cancellation, ("value", true));

    /// <inheritdoc />
    public async ValueTask Restore(string window, CancellationToken cancellation = default)
        => await Command("maximize", window, cancellation, ("value", false));

    /// <inheritdoc />
    public async ValueTask Move(string window, int x, int y, int? width, int? height, CancellationToken cancellation = default)
    {
        await Command("move", window, cancellation, ("x", x), ("y", y));
        if (width is int newWidth && height is int newHeight)
        {
            await Command("resize", window, cancellation, ("width", newWidth), ("height", newHeight));
        }
    }

    /// <inheritdoc />
    public async ValueTask SendKey(string key, IReadOnlyList<string> modifiers, CancellationToken cancellation = default)
    {
        string name = keys.Key(key);
        string[] presses = [.. modifiers.Select(keys.Press)];
        foreach (string press in presses)
        {
            await link.Call("inject_key", new Dictionary<string, object?> { ["key"] = press, ["state"] = "press" }, cancellation);
        }

        try
        {
            await Tap(name, cancellation);
        }
        finally
        {
            foreach (string press in presses.Reverse())
            {
                await link.Call("inject_key", new Dictionary<string, object?> { ["key"] = press, ["state"] = "release" }, CancellationToken.None);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask TypeText(string text, CancellationToken cancellation = default)
        => await link.Call("inject_text", new Dictionary<string, object?> { ["text"] = text }, cancellation);

    /// <inheritdoc />
    public async ValueTask MovePointer(int x, int y, CancellationToken cancellation = default)
        => await link.Call("inject_motion", new Dictionary<string, object?> { ["x"] = x, ["y"] = y }, cancellation);

    /// <inheritdoc />
    public async ValueTask ClickPointer(string button, int count, CancellationToken cancellation = default)
    {
        for (int index = 0; index < count; index++)
        {
            if (index > 0)
            {
                await Task.Delay(clickGap, cancellation);
            }

            await link.Call("inject_button", new Dictionary<string, object?> { ["button"] = keys.Button(button), ["state"] = "click" }, cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask ScrollPointer(int deltaX, int deltaY, CancellationToken cancellation = default)
        => await link.Call("inject_axis", new Dictionary<string, object?> { ["dx"] = deltaX, ["dy"] = deltaY }, cancellation);

    /// <inheritdoc />
    public async ValueTask<DesktopPoint> PointerPosition(CancellationToken cancellation = default)
    {
        JsonObject reply = await link.Call("pointer", null, cancellation);
        return new DesktopPoint((int)Math.Round(reply["x"]?.GetValue<double>() ?? 0), (int)Math.Round(reply["y"]?.GetValue<double>() ?? 0));
    }

    /// <inheritdoc />
    public async ValueTask<string> Screenshot(DesktopCaptureRequest request, CancellationToken cancellation = default)
    {
        List<DesktopDisplayInfo> displays = await ReadDisplays(cancellation);
        if (displays.Count == 0)
        {
            throw ScriptException.ProcessError("The compositor has no outputs to capture");
        }

        int left = displays.Min(display => display.X);
        int top = displays.Min(display => display.Y);
        int right = displays.Max(display => display.X + display.Width);
        int bottom = displays.Max(display => display.Y + display.Height);
        int regionX = left;
        int regionY = top;
        int regionWidth = right - left;
        int regionHeight = bottom - top;
        if (request.Window is { } window)
        {
            DesktopWindowInfo found = (await ReadWindows(cancellation)).FirstOrDefault(candidate => candidate.Identifier == window) ?? throw ScriptException.NotFoundError($"There is no window {window}");
            (regionX, regionY, regionWidth, regionHeight) = (found.X, found.Y, found.Width, found.Height);
        }
        else if (request.HasRegion)
        {
            regionX = left + (request.X ?? 0);
            regionY = top + (request.Y ?? 0);
            regionWidth = request.Width ?? right - regionX;
            regionHeight = request.Height ?? bottom - regionY;
        }

        if (regionWidth <= 0 || regionHeight <= 0)
        {
            throw ScriptException.ValueError("The screenshot region is empty");
        }

        using SKBitmap canvas = new(regionWidth, regionHeight);
        using SKCanvas painter = new(canvas);
        painter.Clear(SKColors.Black);
        foreach (DesktopDisplayInfo display in displays)
        {
            string path = await Capture(display.Name, cancellation);
            try
            {
                using SKBitmap shot = SKBitmap.Decode(path) ?? throw ScriptException.ProcessError("The compositor returned an unreadable screenshot");
                painter.DrawBitmap(shot, new SKRect(display.X - regionX, display.Y - regionY, display.X - regionX + display.Width, display.Y - regionY + display.Height));
            }
            finally
            {
                File.Delete(path);
            }
        }

        string output = Path.Combine(Path.GetTempPath(), $"ctrl-shot-{Guid.NewGuid():N}.png");
        using SKImage image = SKImage.FromBitmap(canvas);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        await using FileStream stream = File.Create(output);
        data.SaveTo(stream);
        return output;
    }

    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable> RegisterHotkey(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default)
        => await link.Grab(keys.Key(key), [.. modifiers.Select(keys.Grab)], pressed, cancellation);
}
