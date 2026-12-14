namespace Markwardt.ControlScript;

/// <summary>
/// The real platform on SDL3. It must be created, pumped and disposed on one thread. Video initialization fails with <see cref="PlatformUnavailableException" /> when no display server is reachable.
/// </summary>
internal sealed class SdlPlatform : IPlatform
{
    /// <summary>
    /// Initializes SDL video.
    /// </summary>
    /// <exception cref="PlatformUnavailableException">SDL video could not start.</exception>
    public SdlPlatform()
    {
        SDL3.SDL.SetHint(SDL3.SDL.Hints.MouseFocusClickthrough, "1");
        SDL3.SDL.SetHint(SDL3.SDL.Hints.VideoAllowScreensaver, "1");
        SDL3.SDL.SetHint(SDL3.SDL.Hints.AppName, "ctrl");
        if (!SDL3.SDL.Init(SDL3.SDL.InitFlags.Video))
        {
            throw new PlatformUnavailableException($"SDL video could not start: {SDL3.SDL.GetError()}");
        }

        Dialogs = new SdlDialogs();
        waylandDisplay = SDL3.SDL.GetPointerProperty(SDL3.SDL.GetGlobalProperties(), SDL3.SDL.Props.GlobalVideoWaylandWLDisplayPointer, 0);
    }

    private readonly Dictionary<uint, SdlPlatformWindow> windows = [];

    private readonly ISdlKeyMap keyMap = new SdlKeyMap();

    private readonly ISdlCursors cursors = new SdlCursors();

    // Zero on X11, where Xlib itself ends the process when the server goes away.
    private readonly nint waylandDisplay;

    private bool disposed;
    private bool lost;

    /// <inheritdoc />
    public string Name => $"SDL3 ({SDL3.SDL.GetCurrentVideoDriver()})";

    /// <inheritdoc />
    public bool IsHeadless => false;

    /// <inheritdoc />
    public bool IsLost => lost;

    /// <inheritdoc />
    public double NowMilliseconds => SDL3.SDL.GetTicksNS() / 1_000_000.0;

    /// <inheritdoc />
    public IPlatformClipboard Clipboard { get; } = new SdlClipboard();

    /// <inheritdoc />
    public IPlatformDialogs Dialogs { get; }

    /// <inheritdoc />
    public IReadOnlyList<IPlatformWindow> Windows => [.. windows.Values];

    /// <inheritdoc />
    public IReadOnlyList<DisplayInfo> GetDisplays()
    {
        uint primary = SDL3.SDL.GetPrimaryDisplay();
        uint[]? ids = SDL3.SDL.GetDisplays(out _);
        List<DisplayInfo> result = [];
        foreach (uint id in ids ?? [])
        {
            if (!SDL3.SDL.GetDisplayBounds(id, out SDL3.SDL.Rect bounds))
            {
                continue;
            }

            float scale = SDL3.SDL.GetDisplayContentScale(id);
            result.Add(new DisplayInfo { Name = SDL3.SDL.GetDisplayName(id) ?? $"Display {id}", X = bounds.X, Y = bounds.Y, Width = bounds.W, Height = bounds.H, Scale = scale > 0 ? scale : 1, IsPrimary = id == primary });
        }

        return [.. result.OrderByDescending(display => display.IsPrimary)];
    }

    /// <inheritdoc />
    public IPlatformWindow CreateWindow(PlatformWindowOptions options)
    {
        if (lost)
        {
            throw new PlatformUnavailableException("The connection to the display was lost");
        }

        SdlPlatformWindow window = new(this, keyMap, cursors, options);
        windows[window.Id] = window;
        return window;
    }

    /// <inheritdoc />
    public int PumpEvents(int timeoutMilliseconds = 0)
    {
        // A lost Wayland connection stays readable, so waiting on it returns at once forever and would keep a core busy.
        if (lost)
        {
            return 0;
        }

        int count = 0;
        SDL3.SDL.Event sdlEvent;
        bool any = timeoutMilliseconds > 0 ? SDL3.SDL.WaitEventTimeout(out sdlEvent, timeoutMilliseconds) : SDL3.SDL.PollEvent(out sdlEvent);
        while (any)
        {
            if (Route(sdlEvent))
            {
                count++;
            }

            any = SDL3.SDL.PollEvent(out sdlEvent);
        }

        lost = waylandDisplay != 0 && WaylandError(waylandDisplay) != 0;
        return count;
    }

    /// <inheritdoc />
    public void Wake()
    {
        SDL3.SDL.Event wake = default;
        wake.Type = (uint)SDL3.SDL.EventType.User;
        SDL3.SDL.PushEvent(ref wake);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        foreach (SdlPlatformWindow window in windows.Values.ToArray())
        {
            window.Close();
        }

        cursors.Dispose();
        SDL3.SDL.Quit();
    }

    [DllImport("libwayland-client.so.0", EntryPoint = "wl_display_get_error")]
    private static extern int WaylandError(nint display);

    /// <summary>
    /// Forgets a closed window.
    /// </summary>
    /// <param name="window">The window.</param>
    internal void Remove(SdlPlatformWindow window)
        => windows.Remove(window.Id);

    private bool Route(in SDL3.SDL.Event sdlEvent)
    {
        uint windowId = sdlEvent.Type switch
        {
            >= (uint)SDL3.SDL.EventType.WindowShown and <= (uint)SDL3.SDL.EventType.WindowHDRStateChanged => sdlEvent.Window.WindowID,
            (uint)SDL3.SDL.EventType.KeyDown or (uint)SDL3.SDL.EventType.KeyUp => sdlEvent.Key.WindowID,
            (uint)SDL3.SDL.EventType.TextInput => sdlEvent.Text.WindowID,
            (uint)SDL3.SDL.EventType.TextEditing => sdlEvent.Edit.WindowID,
            (uint)SDL3.SDL.EventType.MouseMotion => sdlEvent.Motion.WindowID,
            (uint)SDL3.SDL.EventType.MouseButtonDown or (uint)SDL3.SDL.EventType.MouseButtonUp => sdlEvent.Button.WindowID,
            (uint)SDL3.SDL.EventType.MouseWheel => sdlEvent.Wheel.WindowID,
            (uint)SDL3.SDL.EventType.DropFile or (uint)SDL3.SDL.EventType.DropBegin or (uint)SDL3.SDL.EventType.DropComplete => sdlEvent.Drop.WindowID,
            _ => 0,
        };
        if (!windows.TryGetValue(windowId, out SdlPlatformWindow? window))
        {
            return false;
        }

        window.Dispatch(sdlEvent);
        return true;
    }
}
