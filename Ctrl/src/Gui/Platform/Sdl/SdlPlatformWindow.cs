namespace Markwardt.ControlScript;

/// <summary>
/// A window on SDL: renders by blitting the Skia CPU bitmap to the window surface and translates SDL events into <see cref="WindowEvent" /> values.
/// </summary>
internal sealed class SdlPlatformWindow : IPlatformWindow
{
    /// <summary>
    /// Creates the SDL window.
    /// </summary>
    /// <param name="platform">The owning platform.</param>
    /// <param name="keyMap">The key translation.</param>
    /// <param name="cursors">The cursor cache.</param>
    /// <param name="options">The window settings.</param>
    /// <exception cref="PlatformUnavailableException">SDL could not create the window.</exception>
    public SdlPlatformWindow(SdlPlatform platform, ISdlKeyMap keyMap, ISdlCursors cursors, PlatformWindowOptions options)
    {
        this.platform = platform;
        this.keyMap = keyMap;
        this.cursors = cursors;
        hitTestCallback = OnHitTest;
        Kind = options.Kind;
        Decorated = options.Decorated && options.Kind is not WindowKind.Popup;
        Resizable = options.Resizable;
        SDL3.SDL.WindowFlags flags = SDL3.SDL.WindowFlags.HighPixelDensity;
        flags |= Resizable ? SDL3.SDL.WindowFlags.Resizable : 0;
        flags |= Decorated ? 0 : SDL3.SDL.WindowFlags.Borderless;
        flags |= options.Transparent ? SDL3.SDL.WindowFlags.Transparent : 0;
        flags |= options.AlwaysOnTop || options.Kind is WindowKind.Popup ? SDL3.SDL.WindowFlags.AlwaysOnTop : 0;
        flags |= options.FullScreen ? SDL3.SDL.WindowFlags.Fullscreen : 0;
        flags |= options.Kind is WindowKind.Tool ? SDL3.SDL.WindowFlags.Utility : 0;
        Handle = SDL3.SDL.CreateWindow(options.Title, Math.Max(1, options.Width), Math.Max(1, options.Height), flags);
        if (Handle == 0)
        {
            throw new PlatformUnavailableException($"SDL could not create a window: {SDL3.SDL.GetError()}");
        }

        Id = SDL3.SDL.GetWindowID(Handle);
        Title = options.Title;
        SetSizeLimits(options.MinimumWidth, options.MinimumHeight, options.MaximumWidth, options.MaximumHeight);
        if (options.Parent is SdlPlatformWindow parent)
        {
            SDL3.SDL.SetWindowParent(Handle, parent.Handle);
            SDL3.SDL.SetWindowModal(Handle, options.Kind is WindowKind.Dialog);
        }

        SetIcon(options.IconPath);
        lastScale = Scale;
        NeedsRedraw = true;
    }

    private readonly SdlPlatform platform;

    private readonly ISdlKeyMap keyMap;

    private readonly ISdlCursors cursors;

    private readonly List<string> pendingDrops = [];

    private readonly SDL3.SDL.HitTest hitTestCallback;

    private IWindowHitTest? hitTester;

    private double lastScale = 1;

    private double dropX;

    private double dropY;

    private bool presentedOnce;

    private bool textInputActive;

    /// <inheritdoc />
    public event Action<WindowEvent>? EventReceived;

    /// <summary>
    /// Gets the native SDL window handle.
    /// </summary>
    public nint Handle { get; private set; }

    /// <inheritdoc />
    public uint Id { get; }

    /// <inheritdoc />
    public WindowKind Kind { get; }

    /// <inheritdoc />
    public bool IsClosed => Handle == 0;

    /// <inheritdoc />
    public bool Decorated { get; private set; }

    /// <inheritdoc />
    public bool Resizable { get; private set; }

    /// <inheritdoc />
    public string Title { get; private set; }

    /// <inheritdoc />
    public int Width
    {
        get
        {
            SDL3.SDL.GetWindowSize(Handle, out int width, out _);
            return width;
        }
    }

    /// <inheritdoc />
    public int Height
    {
        get
        {
            SDL3.SDL.GetWindowSize(Handle, out _, out int height);
            return height;
        }
    }

    /// <inheritdoc />
    public double Scale
    {
        get
        {
            float density = Handle == 0 ? 1 : SDL3.SDL.GetWindowPixelDensity(Handle);
            return density > 0 ? density : 1;
        }
    }

    /// <inheritdoc />
    public bool IsMinimized => HasFlag(SDL3.SDL.WindowFlags.Minimized);

    /// <inheritdoc />
    public bool IsMaximized => HasFlag(SDL3.SDL.WindowFlags.Maximized);

    /// <inheritdoc />
    public bool IsFocused => HasFlag(SDL3.SDL.WindowFlags.InputFocus);

    /// <inheritdoc />
    public bool NeedsRedraw { get; private set; }

    /// <inheritdoc />
    public void SetHitTest(IWindowHitTest? hitTest)
    {
        hitTester = hitTest;
        if (Handle != 0)
        {
            SDL3.SDL.SetWindowHitTest(Handle, hitTest is null ? null! : hitTestCallback, 0);
        }
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        Title = title;
        SDL3.SDL.SetWindowTitle(Handle, title);
    }

    /// <inheritdoc />
    public void SetSize(int width, int height)
    {
        SDL3.SDL.SetWindowSize(Handle, Math.Max(1, width), Math.Max(1, height));
        NeedsRedraw = true;
    }

    /// <inheritdoc />
    public void SetSizeLimits(int? minimumWidth, int? minimumHeight, int? maximumWidth, int? maximumHeight)
    {
        SDL3.SDL.SetWindowMinimumSize(Handle, minimumWidth ?? 0, minimumHeight ?? 0);
        SDL3.SDL.SetWindowMaximumSize(Handle, maximumWidth ?? 0, maximumHeight ?? 0);
    }

    /// <inheritdoc />
    public void SetResizable(bool resizable)
    {
        Resizable = resizable;
        SDL3.SDL.SetWindowResizable(Handle, resizable);
    }

    /// <inheritdoc />
    public void SetDecorated(bool decorated)
    {
        Decorated = decorated;
        SDL3.SDL.SetWindowBordered(Handle, decorated);
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop)
        => SDL3.SDL.SetWindowAlwaysOnTop(Handle, alwaysOnTop);

    /// <inheritdoc />
    public void SetFullScreen(bool fullScreen)
        => SDL3.SDL.SetWindowFullscreen(Handle, fullScreen);

    /// <inheritdoc />
    public void SetIcon(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        using SKBitmap? decoded = SKBitmap.Decode(path);
        if (decoded is null)
        {
            return;
        }

        using SKBitmap converted = decoded.Copy(SKColorType.Rgba8888);
        nint surface = SDL3.SDL.CreateSurface(converted.Width, converted.Height, SDL3.SDL.PixelFormat.ABGR8888);
        if (surface == 0)
        {
            return;
        }

        SDL3.SDL.Surface native = Marshal.PtrToStructure<SDL3.SDL.Surface>(surface);
        int rowBytes = converted.Width * 4;
        byte[] line = new byte[rowBytes];
        for (int row = 0; row < converted.Height; row++)
        {
            Marshal.Copy(converted.GetPixels() + (row * converted.RowBytes), line, 0, rowBytes);
            Marshal.Copy(line, 0, native.Pixels + (row * native.Pitch), rowBytes);
        }

        SDL3.SDL.SetWindowIcon(Handle, surface);
        SDL3.SDL.DestroySurface(surface);
    }

    /// <inheritdoc />
    public void SetCursor(SceneCursorShape cursor)
    {
        nint native = cursors.Get(cursor);
        if (native != 0)
        {
            SDL3.SDL.SetCursor(native);
        }
    }

    /// <inheritdoc />
    public void Minimize()
        => SDL3.SDL.MinimizeWindow(Handle);

    /// <inheritdoc />
    public void Maximize()
        => SDL3.SDL.MaximizeWindow(Handle);

    /// <inheritdoc />
    public void Restore()
        => SDL3.SDL.RestoreWindow(Handle);

    /// <inheritdoc />
    public void Focus()
        => SDL3.SDL.RaiseWindow(Handle);

    /// <inheritdoc />
    public void StartTextInput()
    {
        if (!textInputActive)
        {
            textInputActive = true;
            SDL3.SDL.StartTextInput(Handle);
        }
    }

    /// <inheritdoc />
    public void StopTextInput()
    {
        if (textInputActive)
        {
            textInputActive = false;
            SDL3.SDL.StopTextInput(Handle);
        }
    }

    /// <inheritdoc />
    public void SetTextInputArea(int x, int y, int width, int height)
    {
        SDL3.SDL.Rect area = new() { X = x, Y = y, W = width, H = height };
        SDL3.SDL.SetTextInputArea(Handle, in area, 0);
    }

    /// <inheritdoc />
    public void RequestRedraw()
        => NeedsRedraw = true;

    /// <inheritdoc />
    public void Present(SKBitmap bitmap)
    {
        if (Handle == 0)
        {
            return;
        }

        nint target = SDL3.SDL.GetWindowSurface(Handle);
        if (target == 0)
        {
            return;
        }

        using SKBitmap? converted = bitmap.ColorType is SKColorType.Rgba8888 or SKColorType.Bgra8888 ? null : bitmap.Copy(SKColorType.Rgba8888);
        SKBitmap pixels = converted ?? bitmap;
        SDL3.SDL.PixelFormat format = pixels.ColorType == SKColorType.Bgra8888 ? SDL3.SDL.PixelFormat.ARGB8888 : SDL3.SDL.PixelFormat.ABGR8888;
        nint source = SDL3.SDL.CreateSurfaceFrom(pixels.Width, pixels.Height, format, pixels.GetPixels(), pixels.RowBytes);
        if (source == 0)
        {
            return;
        }

        SDL3.SDL.SetSurfaceBlendMode(source, SDL3.SDL.BlendMode.None);
        SDL3.SDL.BlitSurface(source, 0, target, 0);
        SDL3.SDL.DestroySurface(source);
        SDL3.SDL.UpdateWindowSurface(Handle);
        presentedOnce = true;
        NeedsRedraw = false;
    }

    /// <inheritdoc />
    public SKBitmap? Capture()
    {
        if (Handle == 0 || !presentedOnce)
        {
            return null;
        }

        nint surface = SDL3.SDL.GetWindowSurface(Handle);
        nint converted = surface == 0 ? 0 : SDL3.SDL.ConvertSurface(surface, SDL3.SDL.PixelFormat.ABGR8888);
        if (converted == 0)
        {
            return null;
        }

        SDL3.SDL.Surface native = Marshal.PtrToStructure<SDL3.SDL.Surface>(converted);
        SKBitmap bitmap = new(new SKImageInfo(native.Width, native.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        int rowBytes = native.Width * 4;
        byte[] line = new byte[rowBytes];
        for (int row = 0; row < native.Height; row++)
        {
            Marshal.Copy(native.Pixels + (row * native.Pitch), line, 0, rowBytes);
            Marshal.Copy(line, 0, bitmap.GetPixels() + (row * bitmap.RowBytes), rowBytes);
        }

        SDL3.SDL.DestroySurface(converted);
        return bitmap;
    }

    /// <inheritdoc />
    public void Close()
    {
        if (Handle == 0)
        {
            return;
        }

        nint handle = Handle;
        SDL3.SDL.SetWindowHitTest(handle, null!, 0);
        Handle = 0;
        platform.Remove(this);
        SDL3.SDL.DestroyWindow(handle);
    }

    /// <inheritdoc />
    public void Dispose()
        => Close();

    /// <summary>
    /// Translates one SDL event addressed to this window and raises the matching <see cref="WindowEvent" />.
    /// </summary>
    /// <param name="sdlEvent">The SDL event.</param>
    internal void Dispatch(in SDL3.SDL.Event sdlEvent)
    {
        switch ((SDL3.SDL.EventType)sdlEvent.Type)
        {
            case SDL3.SDL.EventType.MouseMotion:
                Raise(new PointerMoveEvent { X = sdlEvent.Motion.X, Y = sdlEvent.Motion.Y, Modifiers = CurrentModifiers() });
                break;
            case SDL3.SDL.EventType.MouseButtonDown or SDL3.SDL.EventType.MouseButtonUp:
                RaiseButton(sdlEvent.Button);
                break;
            case SDL3.SDL.EventType.MouseWheel:
                double direction = sdlEvent.Wheel.Direction == SDL3.SDL.MouseWheelDirection.Flipped ? -1 : 1;
                Raise(new WheelEvent { X = sdlEvent.Wheel.MouseX, Y = sdlEvent.Wheel.MouseY, DeltaX = sdlEvent.Wheel.X * direction, DeltaY = sdlEvent.Wheel.Y * direction, Modifiers = CurrentModifiers() });
                break;
            case SDL3.SDL.EventType.WindowMouseLeave:
                Raise(new PointerLeaveEvent());
                break;
            case SDL3.SDL.EventType.KeyDown or SDL3.SDL.EventType.KeyUp:
                Key key = keyMap.MapKey(sdlEvent.Key.Key);
                if (key != Key.Unknown)
                {
                    Raise(new KeyEvent { Key = key, Pressed = sdlEvent.Key.Down, Repeat = sdlEvent.Key.Repeat, Modifiers = keyMap.MapModifiers(sdlEvent.Key.Mod) });
                }

                break;
            case SDL3.SDL.EventType.TextInput:
                Raise(new TextInputEvent { Text = Marshal.PtrToStringUTF8(sdlEvent.Text.Text) ?? string.Empty });
                break;
            case SDL3.SDL.EventType.TextEditing:
                Raise(new TextEditingEvent { Text = Marshal.PtrToStringUTF8(sdlEvent.Edit.Text) ?? string.Empty, Start = sdlEvent.Edit.Start, Length = sdlEvent.Edit.Length });
                break;
            case SDL3.SDL.EventType.WindowResized:
                NeedsRedraw = true;
                Raise(new ResizeEvent { Width = sdlEvent.Window.Data1, Height = sdlEvent.Window.Data2 });
                break;
            case SDL3.SDL.EventType.WindowPixelSizeChanged or SDL3.SDL.EventType.WindowDisplayScaleChanged:
                NeedsRedraw = true;
                RaiseScaleIfChanged();
                break;
            case SDL3.SDL.EventType.WindowExposed:
                NeedsRedraw = true;
                Raise(new ExposeEvent());
                break;
            case SDL3.SDL.EventType.WindowFocusGained or SDL3.SDL.EventType.WindowFocusLost:
                Raise(new FocusEvent { Gained = (SDL3.SDL.EventType)sdlEvent.Type == SDL3.SDL.EventType.WindowFocusGained });
                break;
            case SDL3.SDL.EventType.WindowCloseRequested:
                Raise(new CloseRequestEvent());
                break;
            case SDL3.SDL.EventType.DropBegin:
                pendingDrops.Clear();
                break;
            case SDL3.SDL.EventType.DropFile:
                pendingDrops.Add(Marshal.PtrToStringUTF8(sdlEvent.Drop.Data) ?? string.Empty);
                dropX = sdlEvent.Drop.X;
                dropY = sdlEvent.Drop.Y;
                break;
            case SDL3.SDL.EventType.DropComplete:
                if (pendingDrops.Count > 0)
                {
                    Raise(new FileDropEvent { Paths = [.. pendingDrops], X = dropX, Y = dropY });
                    pendingDrops.Clear();
                }

                break;
        }
    }

    private SDL3.SDL.HitTestResult OnHitTest(nint window, in SDL3.SDL.Point area, nint data)
    {
        try
        {
            if (hitTester is null)
            {
                return SDL3.SDL.HitTestResult.Normal;
            }

            return hitTester.HitTest(area.X, area.Y) switch
            {
                WindowHitArea.Draggable => SDL3.SDL.HitTestResult.Draggable,
                WindowHitArea.ResizeTopLeft => SDL3.SDL.HitTestResult.ResizeTopLeft,
                WindowHitArea.ResizeTop => SDL3.SDL.HitTestResult.ResizeTop,
                WindowHitArea.ResizeTopRight => SDL3.SDL.HitTestResult.ResizeTopRight,
                WindowHitArea.ResizeRight => SDL3.SDL.HitTestResult.ResizeRight,
                WindowHitArea.ResizeBottomRight => SDL3.SDL.HitTestResult.ResizeBottomRight,
                WindowHitArea.ResizeBottom => SDL3.SDL.HitTestResult.ResizeBottom,
                WindowHitArea.ResizeBottomLeft => SDL3.SDL.HitTestResult.ResizeBottomLeft,
                WindowHitArea.ResizeLeft => SDL3.SDL.HitTestResult.ResizeLeft,
                _ => SDL3.SDL.HitTestResult.Normal,
            };
        }
        catch (Exception)
        {
            return SDL3.SDL.HitTestResult.Normal;
        }
    }

    private ModifierKey CurrentModifiers()
        => keyMap.MapModifiers(SDL3.SDL.GetModState());

    private void RaiseButton(SDL3.SDL.MouseButtonEvent button)
    {
        MouseButton? mapped = button.Button switch
        {
            1 => MouseButton.Left,
            2 => MouseButton.Middle,
            3 => MouseButton.Right,
            _ => null,
        };
        if (mapped is not null)
        {
            Raise(new PointerButtonEvent { X = button.X, Y = button.Y, Button = mapped.Value, Pressed = button.Down, ClickCount = Math.Max(1, (int)button.Clicks), Modifiers = CurrentModifiers() });
        }
    }

    private void RaiseScaleIfChanged()
    {
        double scale = Scale;
        if (Math.Abs(scale - lastScale) > 0.001)
        {
            lastScale = scale;
            Raise(new ScaleChangedEvent { Scale = scale });
        }
    }

    private void Raise(WindowEvent windowEvent)
        => EventReceived?.Invoke(windowEvent);

    private bool HasFlag(SDL3.SDL.WindowFlags flag)
        => Handle != 0 && (SDL3.SDL.GetWindowFlags(Handle) & flag) != 0;
}
