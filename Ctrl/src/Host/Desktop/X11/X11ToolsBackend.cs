namespace Markwardt.ControlScript;

/// <summary>
/// The backend of an X11 session, driving the standard tools: <c>wmctrl</c> and <c>xprop</c> for windows, <c>xdotool</c> for input, <c>maim</c>, <c>scrot</c> or <c>import</c> for screenshots and <c>xrandr</c> for displays; global hotkeys use X key grabs.
/// </summary>
/// <param name="tools">Runs the tools.</param>
/// <param name="parser">Parses their output.</param>
/// <param name="keys">Maps keys to X names.</param>
/// <param name="hotkeys">Grabs keys.</param>
internal sealed class X11ToolsBackend(IDesktopTools tools, IX11OutputParser parser, IDesktopKeys keys, IX11Hotkeys hotkeys) : IDesktopBackend
{
    private readonly HashSet<string> capabilities = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> reasons = new(StringComparer.Ordinal);
    private string? capture;

    /// <inheritdoc />
    public string Name => "X11 tools";

    /// <inheritdoc />
    public IReadOnlySet<string> Capabilities => capabilities;

    private void Offer(string capability, bool present, string reason)
    {
        if (present)
        {
            capabilities.Add(capability);
        }
        else
        {
            reasons[capability] = reason;
        }
    }

    private string Identifier(string window)
        => parser.ParseIdentifier(window) is long id ? "0x" + id.ToString("x", CultureInfo.InvariantCulture) : throw ScriptException.ValueError($"'{window}' is not a window identifier");

    private ScriptException Failure(string tool, DesktopToolResult result, string identifier)
    {
        string text = result.Error.Trim();
        return text.Contains("Cannot find", StringComparison.OrdinalIgnoreCase) || text.Contains("BadWindow", StringComparison.Ordinal) || text.Contains("No such window", StringComparison.OrdinalIgnoreCase)
            ? ScriptException.NotFoundError($"The window {identifier} does not exist")
            : ScriptException.ProcessError($"{tool} failed with exit code {result.ExitCode}: {text}");
    }

    private async ValueTask EnsureExists(string identifier, CancellationToken cancellation = default)
    {
        if (!tools.Has("xprop"))
        {
            return;
        }

        DesktopToolResult result = await tools.Run("xprop", ["-id", identifier, "WM_CLASS"], cancellation);
        if (!result.Success && (result.Error.Contains("BadWindow", StringComparison.Ordinal) || result.Error.Contains("No such window", StringComparison.OrdinalIgnoreCase)))
        {
            throw ScriptException.NotFoundError($"The window {identifier} does not exist");
        }
    }

    private async ValueTask<DesktopToolResult> Require(string tool, IReadOnlyList<string> arguments, string identifier, CancellationToken cancellation = default)
    {
        DesktopToolResult result = await tools.Run(tool, arguments, cancellation);
        return result.Success ? result : throw Failure(tool, result, identifier);
    }

    private async ValueTask<IReadOnlyDictionary<string, string>> Properties(string identifier, IReadOnlyList<string> names, CancellationToken cancellation = default)
    {
        DesktopToolResult result = await tools.Run("xprop", ["-id", identifier, .. names], cancellation);
        return result.Success ? parser.ParseProperties(result.Output) : new Dictionary<string, string>();
    }

    private async ValueTask<long?> ActiveWindow(CancellationToken cancellation = default)
    {
        DesktopToolResult result = await tools.Run("xprop", ["-root", "_NET_ACTIVE_WINDOW"], cancellation);
        return result.Success && parser.ParseProperties(result.Output).TryGetValue("_NET_ACTIVE_WINDOW", out string? value) ? parser.ParseWindowId(value) : null;
    }

    private DesktopWindowInfo Describe(DesktopWindowInfo window, IReadOnlyDictionary<string, string> properties, long? active)
    {
        IReadOnlyList<string> states = properties.TryGetValue("_NET_WM_STATE", out string? state) ? parser.ParseList(state) : [];
        IReadOnlyList<string> classes = properties.TryGetValue("WM_CLASS", out string? names) ? parser.ParseList(names) : [];
        string application = classes.Count >= 2 ? classes[1] : window.ApplicationName;
        return window with
        {
            ApplicationName = application,
            IsMinimized = states.Contains("_NET_WM_STATE_HIDDEN"),
            IsMaximized = states.Contains("_NET_WM_STATE_MAXIMIZED_VERT") && states.Contains("_NET_WM_STATE_MAXIMIZED_HORZ"),
            IsFocused = active is long id && parser.ParseIdentifier(window.Identifier) == id,
        };
    }

    private bool Hidden(IReadOnlyDictionary<string, string> properties)
        => properties.TryGetValue("_NET_WM_WINDOW_TYPE", out string? type) && parser.ParseList(type).Any(item => item is "_NET_WM_WINDOW_TYPE_DESKTOP" or "_NET_WM_WINDOW_TYPE_DOCK");

    private async ValueTask<DesktopWindowInfo> Find(string identifier, CancellationToken cancellation = default)
    {
        long wanted = parser.ParseIdentifier(identifier)!.Value;
        return (await Windows(cancellation)).FirstOrDefault(window => parser.ParseIdentifier(window.Identifier) == wanted) ?? throw ScriptException.NotFoundError($"The window {identifier} does not exist");
    }

    /// <summary>
    /// Detects which tools and which window manager are present and fixes the capability set.
    /// </summary>
    /// <param name="cancellation">Cancels the probe.</param>
    /// <returns>A task completing when <see cref="Capabilities"/> is final.</returns>
    public async ValueTask Probe(CancellationToken cancellation = default)
    {
        capabilities.Clear();
        reasons.Clear();
        bool xprop = tools.Has("xprop");
        bool wmctrl = tools.Has("wmctrl");
        bool xdotool = tools.Has("xdotool");
        capture = new[] { "maim", "scrot", "import" }.FirstOrDefault(tools.Has);
        bool reachable;
        bool windowManager = false;
        if (xprop)
        {
            DesktopToolResult root = await tools.Run("xprop", ["-root", "_NET_SUPPORTING_WM_CHECK"], cancellation);
            reachable = root.Success;
            windowManager = reachable && parser.ParseProperties(root.Output).ContainsKey("_NET_SUPPORTING_WM_CHECK");
        }
        else if (xdotool)
        {
            reachable = (await tools.Run("xdotool", ["getdisplaygeometry"], cancellation)).Success;
        }
        else
        {
            reachable = capture is not null || wmctrl;
        }

        string unreachable = "the X server cannot be reached";
        string noManager = xprop ? "no EWMH window manager is running on this X display" : "xprop is not installed, so a window manager cannot be detected";
        Offer("ListWindows", reachable && windowManager && wmctrl && xprop, !reachable ? unreachable : !wmctrl ? "wmctrl is not installed" : !xprop ? "xprop is not installed" : noManager);
        Offer("ControlWindows", reachable && windowManager && wmctrl, !reachable ? unreachable : !wmctrl ? "wmctrl is not installed" : noManager);
        Offer("SendInput", reachable && xdotool, !reachable ? unreachable : "xdotool is not installed");
        Offer("CaptureScreen", reachable && capture is not null, !reachable ? unreachable : "none of maim, scrot or import is installed");
        Offer("GlobalHotkeys", reachable && hotkeys.IsAvailable, !reachable ? unreachable : $"X key grabs are not available: {hotkeys.UnavailableReason}");
    }

    /// <inheritdoc />
    public string? Reason(string capability)
        => reasons.GetValueOrDefault(capability);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DesktopDisplayInfo>> Displays(CancellationToken cancellation = default)
    {
        if (tools.Has("xrandr"))
        {
            DesktopToolResult result = await tools.Run("xrandr", ["--query"], cancellation);
            IReadOnlyList<DesktopDisplayInfo> displays = result.Success ? parser.ParseDisplays(result.Output) : [];
            if (displays.Count > 0)
            {
                return displays;
            }
        }

        if (tools.Has("xwininfo"))
        {
            DesktopToolResult result = await tools.Run("xwininfo", ["-root"], cancellation);
            if (result.Success && parser.ParseRootWindow(result.Output) is { } root)
            {
                return [root];
            }
        }

        return [];
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DesktopWindowInfo>> Windows(CancellationToken cancellation = default)
    {
        DesktopToolResult list = await tools.Run("wmctrl", ["-lpGx"], cancellation);
        if (!list.Success)
        {
            throw ScriptException.ProcessError($"wmctrl failed with exit code {list.ExitCode}: {list.Error.Trim()}");
        }

        long? active = await ActiveWindow(cancellation);
        List<DesktopWindowInfo> windows = [];
        foreach (DesktopWindowInfo window in parser.ParseWindows(list.Output))
        {
            IReadOnlyDictionary<string, string> properties = await Properties(window.Identifier, ["_NET_WM_STATE", "WM_CLASS", "_NET_WM_WINDOW_TYPE"], cancellation);
            if (!Hidden(properties))
            {
                windows.Add(Describe(window, properties, active));
            }
        }

        return windows;
    }

    /// <inheritdoc />
    public async ValueTask Focus(string window, CancellationToken cancellation = default)
    {
        string identifier = Identifier(window);
        await EnsureExists(identifier, cancellation);
        await Require("wmctrl", ["-i", "-a", identifier], identifier, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Close(string window, CancellationToken cancellation = default)
    {
        string identifier = Identifier(window);
        await EnsureExists(identifier, cancellation);
        await Require("wmctrl", ["-i", "-c", identifier], identifier, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Minimize(string window, CancellationToken cancellation = default)
    {
        string identifier = Identifier(window);
        if (!tools.Has("xdotool"))
        {
            throw ScriptException.UnsupportedError("Minimizing a window needs xdotool, which is not installed", MapValue.Of([new("Capability", "ControlWindows")]));
        }

        await EnsureExists(identifier, cancellation);

        await Require("xdotool", ["windowminimize", identifier], identifier, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Maximize(string window, CancellationToken cancellation = default)
    {
        string identifier = Identifier(window);
        await EnsureExists(identifier, cancellation);
        await Require("wmctrl", ["-i", "-r", identifier, "-b", "add,maximized_vert,maximized_horz"], identifier, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Restore(string window, CancellationToken cancellation = default)
    {
        string identifier = Identifier(window);
        await EnsureExists(identifier, cancellation);
        IReadOnlyDictionary<string, string> properties = await Properties(identifier, ["_NET_WM_STATE"], cancellation);
        IReadOnlyList<string> states = properties.TryGetValue("_NET_WM_STATE", out string? state) ? parser.ParseList(state) : [];
        if (states.Contains("_NET_WM_STATE_MAXIMIZED_VERT") || states.Contains("_NET_WM_STATE_MAXIMIZED_HORZ"))
        {
            await Require("wmctrl", ["-i", "-r", identifier, "-b", "remove,maximized_vert,maximized_horz"], identifier, cancellation);
        }

        if (states.Contains("_NET_WM_STATE_HIDDEN"))
        {
            await Require("wmctrl", ["-i", "-a", identifier], identifier, cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask Move(string window, int x, int y, int? width, int? height, CancellationToken cancellation = default)
    {
        string identifier = Identifier(window);
        await EnsureExists(identifier, cancellation);
        await tools.Run("wmctrl", ["-i", "-r", identifier, "-b", "remove,maximized_vert,maximized_horz"], cancellation);
        string geometry = string.Create(CultureInfo.InvariantCulture, $"0,{x},{y},{width ?? -1},{height ?? -1}");
        await Require("wmctrl", ["-i", "-r", identifier, "-e", geometry], identifier, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask SendKey(string key, IReadOnlyList<string> modifiers, CancellationToken cancellation = default)
    {
        string chord = keys.Chord(key, modifiers);
        await Require("xdotool", ["key", "--clearmodifiers", chord], string.Empty, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask TypeText(string text, CancellationToken cancellation = default)
    {
        foreach (string chunk in text.Chunk(400).Select(characters => new string(characters)))
        {
            await Require("xdotool", ["type", "--clearmodifiers", "--delay", "8", "--", chunk], string.Empty, cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask MovePointer(int x, int y, CancellationToken cancellation = default)
        => await Require("xdotool", ["mousemove", x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture)], string.Empty, cancellation);

    /// <inheritdoc />
    public async ValueTask ClickPointer(string button, int count, CancellationToken cancellation = default)
    {
        string code = button switch
        {
            "Left" => "1",
            "Middle" => "2",
            "Right" => "3",
            _ => throw ScriptException.ValueError($"Unknown mouse button '{button}'"),
        };
        await Require("xdotool", ["click", "--repeat", Math.Clamp(count, 1, 20).ToString(CultureInfo.InvariantCulture), "--delay", "40", code], string.Empty, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask ScrollPointer(int deltaX, int deltaY, CancellationToken cancellation = default)
    {
        if (deltaY != 0)
        {
            await Require("xdotool", ["click", "--repeat", Math.Min(Math.Abs(deltaY), 200).ToString(CultureInfo.InvariantCulture), deltaY > 0 ? "5" : "4"], string.Empty, cancellation);
        }

        if (deltaX != 0)
        {
            await Require("xdotool", ["click", "--repeat", Math.Min(Math.Abs(deltaX), 200).ToString(CultureInfo.InvariantCulture), deltaX > 0 ? "7" : "6"], string.Empty, cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DesktopPoint> PointerPosition(CancellationToken cancellation = default)
    {
        DesktopToolResult result = await Require("xdotool", ["getmouselocation", "--shell"], string.Empty, cancellation);
        return parser.ParsePointer(result.Output) ?? throw ScriptException.ProcessError("xdotool did not report a pointer position");
    }

    /// <inheritdoc />
    public async ValueTask<string> Screenshot(DesktopCaptureRequest request, CancellationToken cancellation = default)
    {
        string tool = capture ?? throw ScriptException.UnsupportedError("Capturing the screen needs maim, scrot or import, and none is installed", MapValue.Of([new("Capability", "CaptureScreen")]));
        (int X, int Y, int Width, int Height)? area = await CaptureArea(request, cancellation);
        string file = Path.Combine(Path.GetTempPath(), $"ctrl-shot-{Guid.NewGuid():N}.png");
        DesktopToolResult result = await tools.Run(tool, CaptureArguments(tool, area, file), cancellation);
        if (!result.Success || !File.Exists(file))
        {
            File.Delete(file);
            throw ScriptException.ProcessError($"{tool} failed with exit code {result.ExitCode}: {result.Error.Trim()}");
        }

        return file;
    }

    private async ValueTask<(int X, int Y, int Width, int Height)?> CaptureArea(DesktopCaptureRequest request, CancellationToken cancellation = default)
    {
        (int X, int Y, int Width, int Height)? bounds = null;
        if (request.Window is not null)
        {
            DesktopWindowInfo window = await Find(Identifier(request.Window), cancellation);
            bounds = (window.X, window.Y, window.Width, window.Height);
        }

        if (!request.HasRegion)
        {
            return bounds;
        }

        if (bounds is null)
        {
            IReadOnlyList<DesktopDisplayInfo> displays = await Displays(cancellation);
            int left = displays.Count == 0 ? 0 : displays.Min(display => display.X);
            int top = displays.Count == 0 ? 0 : displays.Min(display => display.Y);
            int right = displays.Count == 0 ? int.MaxValue : displays.Max(display => display.X + display.Width);
            int bottom = displays.Count == 0 ? int.MaxValue : displays.Max(display => display.Y + display.Height);
            bounds = (left, top, right - left, bottom - top);
        }

        (int originX, int originY, int boundsWidth, int boundsHeight) = bounds.Value;
        int x = Math.Clamp(request.X ?? 0, 0, boundsWidth);
        int y = Math.Clamp(request.Y ?? 0, 0, boundsHeight);
        int width = Math.Min(request.Width ?? boundsWidth - x, boundsWidth - x);
        int height = Math.Min(request.Height ?? boundsHeight - y, boundsHeight - y);
        return width > 0 && height > 0 ? (originX + x, originY + y, width, height) : throw ScriptException.ValueError("The screenshot region is empty");
    }

    private List<string> CaptureArguments(string tool, (int X, int Y, int Width, int Height)? area, string file)
    {
        if (area is not { } rect)
        {
            return tool == "import" ? ["-window", "root", file] : [file];
        }

        string offset = string.Create(CultureInfo.InvariantCulture, $"{rect.Width}x{rect.Height}{(rect.X >= 0 ? "+" : "-")}{Math.Abs(rect.X)}{(rect.Y >= 0 ? "+" : "-")}{Math.Abs(rect.Y)}");
        return tool switch
        {
            "maim" => ["-g", offset, file],
            "scrot" => ["-a", string.Create(CultureInfo.InvariantCulture, $"{rect.X},{rect.Y},{rect.Width},{rect.Height}"), file],
            _ => ["-window", "root", "-crop", offset, "+repage", file],
        };
    }

    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable> RegisterHotkey(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default)
    {
        string keysym = keys.Keysym(key);
        uint mask = modifiers.Aggregate(0u, (current, modifier) => current | keys.Mask(modifier));
        return await hotkeys.Register(keysym, mask, pressed, cancellation);
    }
}
