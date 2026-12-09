namespace Markwardt.ControlScript;

/// <summary>
/// A window of the offscreen platform: a bitmap with programmatic input, so tests and headless runtimes can drive a UI without a display.
/// </summary>
internal interface IOffscreenWindow : IPlatformWindow
{
    /// <summary>
    /// Gets the cursor shape last set.
    /// </summary>
    SceneCursorShape Cursor { get; }

    /// <summary>
    /// Gets the number of frames presented so far.
    /// </summary>
    int PresentCount { get; }

    /// <summary>
    /// Gets a value indicating whether text input is active.
    /// </summary>
    bool IsTextInputActive { get; }

    /// <summary>
    /// Gets the hit test handler set by the controller.
    /// </summary>
    IWindowHitTest? HitTester { get; }

    /// <summary>
    /// Gets the last icon path set.
    /// </summary>
    string? IconPath { get; }

    /// <summary>
    /// Moves the pointer.
    /// </summary>
    /// <param name="x">The horizontal logical coordinate.</param>
    /// <param name="y">The vertical logical coordinate.</param>
    /// <param name="modifiers">The held modifiers.</param>
    void InjectPointerMove(double x, double y, ModifierKey modifiers = ModifierKey.None);

    /// <summary>
    /// Presses a pointer button at a position, moving the pointer there first.
    /// </summary>
    /// <param name="x">The horizontal logical coordinate.</param>
    /// <param name="y">The vertical logical coordinate.</param>
    /// <param name="button">The button.</param>
    /// <param name="clickCount">The click count reported with the press.</param>
    /// <param name="modifiers">The held modifiers.</param>
    void InjectPointerDown(double x, double y, MouseButton button = MouseButton.Left, int clickCount = 1, ModifierKey modifiers = ModifierKey.None);

    /// <summary>
    /// Releases a pointer button at a position, moving the pointer there first.
    /// </summary>
    /// <param name="x">The horizontal logical coordinate.</param>
    /// <param name="y">The vertical logical coordinate.</param>
    /// <param name="button">The button.</param>
    /// <param name="clickCount">The click count reported with the release.</param>
    /// <param name="modifiers">The held modifiers.</param>
    void InjectPointerUp(double x, double y, MouseButton button = MouseButton.Left, int clickCount = 1, ModifierKey modifiers = ModifierKey.None);

    /// <summary>
    /// Presses and releases a button at a position.
    /// </summary>
    /// <param name="x">The horizontal logical coordinate.</param>
    /// <param name="y">The vertical logical coordinate.</param>
    /// <param name="button">The button.</param>
    /// <param name="clickCount">The click count reported with the press and release.</param>
    /// <param name="modifiers">The held modifiers.</param>
    void InjectClick(double x, double y, MouseButton button = MouseButton.Left, int clickCount = 1, ModifierKey modifiers = ModifierKey.None);

    /// <summary>
    /// Moves the pointer out of the window.
    /// </summary>
    void InjectPointerLeave();

    /// <summary>
    /// Scrolls the wheel.
    /// </summary>
    /// <param name="x">The horizontal pointer coordinate.</param>
    /// <param name="y">The vertical pointer coordinate.</param>
    /// <param name="deltaX">The horizontal scroll in notches.</param>
    /// <param name="deltaY">The vertical scroll in notches, positive scrolling content up.</param>
    /// <param name="modifiers">The held modifiers.</param>
    void InjectWheel(double x, double y, double deltaX, double deltaY, ModifierKey modifiers = ModifierKey.None);

    /// <summary>
    /// Presses a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The held modifiers.</param>
    /// <param name="repeat">True for an automatic repeat.</param>
    void InjectKeyDown(Key key, ModifierKey modifiers = ModifierKey.None, bool repeat = false);

    /// <summary>
    /// Releases a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The held modifiers.</param>
    void InjectKeyUp(Key key, ModifierKey modifiers = ModifierKey.None);

    /// <summary>
    /// Presses and releases a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The held modifiers.</param>
    void InjectKey(Key key, ModifierKey modifiers = ModifierKey.None);

    /// <summary>
    /// Types text, as the keyboard or an input method would commit it.
    /// </summary>
    /// <param name="text">The text.</param>
    void InjectText(string text);

    /// <summary>
    /// Reports input method composition text.
    /// </summary>
    /// <param name="text">The composition, empty to end it.</param>
    /// <param name="start">The selection start inside the composition.</param>
    /// <param name="length">The selection length inside the composition.</param>
    void InjectComposition(string text, int start = 0, int length = 0);

    /// <summary>
    /// Resizes the window as the user would, and raises the resize event.
    /// </summary>
    /// <param name="width">The logical width.</param>
    /// <param name="height">The logical height.</param>
    void InjectResize(int width, int height);

    /// <summary>
    /// Raises a close request, as the close button of a decorated window would.
    /// </summary>
    void InjectCloseRequest();

    /// <summary>
    /// Gives or takes keyboard focus.
    /// </summary>
    /// <param name="gained">True to gain focus.</param>
    void InjectFocus(bool gained);

    /// <summary>
    /// Drops files on the window.
    /// </summary>
    /// <param name="paths">The dropped paths.</param>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="y">The vertical coordinate.</param>
    void InjectDrop(IReadOnlyList<string> paths, double x = 0, double y = 0);

    /// <summary>
    /// Changes the high-DPI scale and raises the scale event.
    /// </summary>
    /// <param name="scale">The new scale.</param>
    void InjectScale(double scale);
}

/// <inheritdoc />
internal sealed class OffscreenWindow : IOffscreenWindow
{
    /// <summary>
    /// Initializes a window.
    /// </summary>
    /// <param name="platform">The owning platform.</param>
    /// <param name="id">The window identifier.</param>
    /// <param name="options">The creation settings.</param>
    /// <param name="scale">The high-DPI scale.</param>
    public OffscreenWindow(OffscreenPlatform platform, uint id, PlatformWindowOptions options, double scale)
    {
        this.platform = platform;
        Id = id;
        Kind = options.Kind;
        Decorated = options.Decorated;
        Resizable = options.Resizable;
        Title = options.Title;
        Width = options.Width;
        Height = options.Height;
        Scale = scale;
        IconPath = options.IconPath;
        IsFocused = true;
        NeedsRedraw = true;
    }

    private readonly OffscreenPlatform platform;

    private SKBitmap? presented;

    /// <inheritdoc />
    public event Action<WindowEvent>? EventReceived;

    /// <inheritdoc />
    public uint Id { get; }

    /// <inheritdoc />
    public WindowKind Kind { get; }

    /// <inheritdoc />
    public bool IsClosed { get; private set; }

    /// <inheritdoc />
    public bool Decorated { get; private set; }

    /// <inheritdoc />
    public bool Resizable { get; private set; }

    /// <inheritdoc />
    public string Title { get; private set; }

    /// <inheritdoc />
    public int Width { get; private set; }

    /// <inheritdoc />
    public int Height { get; private set; }

    /// <inheritdoc />
    public double Scale { get; private set; }

    /// <inheritdoc />
    public bool IsMinimized { get; private set; }

    /// <inheritdoc />
    public bool IsMaximized { get; private set; }

    /// <inheritdoc />
    public bool IsFocused { get; private set; }

    /// <inheritdoc />
    public bool NeedsRedraw { get; private set; }

    /// <inheritdoc />
    public SceneCursorShape Cursor { get; private set; }

    /// <inheritdoc />
    public int PresentCount { get; private set; }

    /// <inheritdoc />
    public bool IsTextInputActive { get; private set; }

    /// <inheritdoc />
    public IWindowHitTest? HitTester { get; private set; }

    /// <inheritdoc />
    public string? IconPath { get; private set; }

    /// <inheritdoc />
    public void SetHitTest(IWindowHitTest? hitTest)
        => HitTester = hitTest;

    /// <inheritdoc />
    public void SetTitle(string title)
        => Title = title;

    /// <inheritdoc />
    public void SetSize(int width, int height)
    {
        Width = width;
        Height = height;
        NeedsRedraw = true;
        Raise(new ResizeEvent { Width = width, Height = height });
    }

    /// <inheritdoc />
    public void SetSizeLimits(int? minimumWidth, int? minimumHeight, int? maximumWidth, int? maximumHeight)
    {
    }

    /// <inheritdoc />
    public void SetResizable(bool resizable)
        => Resizable = resizable;

    /// <inheritdoc />
    public void SetDecorated(bool decorated)
        => Decorated = decorated;

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop)
    {
    }

    /// <inheritdoc />
    public void SetFullScreen(bool fullScreen)
    {
    }

    /// <inheritdoc />
    public void SetIcon(string? path)
        => IconPath = path ?? IconPath;

    /// <inheritdoc />
    public void SetCursor(SceneCursorShape cursor)
        => Cursor = cursor;

    /// <inheritdoc />
    public void Minimize()
    {
        IsMinimized = true;
        IsMaximized = false;
    }

    /// <inheritdoc />
    public void Maximize()
    {
        IsMinimized = false;
        IsMaximized = true;
    }

    /// <inheritdoc />
    public void Restore()
    {
        IsMinimized = false;
        IsMaximized = false;
    }

    /// <inheritdoc />
    public void Focus()
        => InjectFocus(true);

    /// <inheritdoc />
    public void StartTextInput()
        => IsTextInputActive = true;

    /// <inheritdoc />
    public void StopTextInput()
        => IsTextInputActive = false;

    /// <inheritdoc />
    public void SetTextInputArea(int x, int y, int width, int height)
    {
    }

    /// <inheritdoc />
    public void RequestRedraw()
        => NeedsRedraw = true;

    /// <inheritdoc />
    public void Present(SKBitmap bitmap)
    {
        presented?.Dispose();
        presented = bitmap.Copy();
        PresentCount++;
        NeedsRedraw = false;
    }

    /// <inheritdoc />
    public SKBitmap? Capture()
        => presented?.Copy();

    /// <inheritdoc />
    public void Close()
    {
        if (IsClosed)
        {
            return;
        }

        IsClosed = true;
        platform.Remove(this);
        presented?.Dispose();
        presented = null;
    }

    /// <inheritdoc />
    public void Dispose()
        => Close();

    /// <inheritdoc />
    public void InjectPointerMove(double x, double y, ModifierKey modifiers = ModifierKey.None)
        => Raise(new PointerMoveEvent { X = x, Y = y, Modifiers = modifiers });

    /// <inheritdoc />
    public void InjectPointerDown(double x, double y, MouseButton button = MouseButton.Left, int clickCount = 1, ModifierKey modifiers = ModifierKey.None)
    {
        InjectPointerMove(x, y, modifiers);
        Raise(new PointerButtonEvent { X = x, Y = y, Button = button, Pressed = true, ClickCount = clickCount, Modifiers = modifiers });
    }

    /// <inheritdoc />
    public void InjectPointerUp(double x, double y, MouseButton button = MouseButton.Left, int clickCount = 1, ModifierKey modifiers = ModifierKey.None)
    {
        InjectPointerMove(x, y, modifiers);
        Raise(new PointerButtonEvent { X = x, Y = y, Button = button, Pressed = false, ClickCount = clickCount, Modifiers = modifiers });
    }

    /// <inheritdoc />
    public void InjectClick(double x, double y, MouseButton button = MouseButton.Left, int clickCount = 1, ModifierKey modifiers = ModifierKey.None)
    {
        InjectPointerDown(x, y, button, clickCount, modifiers);
        InjectPointerUp(x, y, button, clickCount, modifiers);
    }

    /// <inheritdoc />
    public void InjectPointerLeave()
        => Raise(new PointerLeaveEvent());

    /// <inheritdoc />
    public void InjectWheel(double x, double y, double deltaX, double deltaY, ModifierKey modifiers = ModifierKey.None)
        => Raise(new WheelEvent { X = x, Y = y, DeltaX = deltaX, DeltaY = deltaY, Modifiers = modifiers });

    /// <inheritdoc />
    public void InjectKeyDown(Key key, ModifierKey modifiers = ModifierKey.None, bool repeat = false)
        => Raise(new KeyEvent { Key = key, Pressed = true, Repeat = repeat, Modifiers = modifiers });

    /// <inheritdoc />
    public void InjectKeyUp(Key key, ModifierKey modifiers = ModifierKey.None)
        => Raise(new KeyEvent { Key = key, Pressed = false, Repeat = false, Modifiers = modifiers });

    /// <inheritdoc />
    public void InjectKey(Key key, ModifierKey modifiers = ModifierKey.None)
    {
        InjectKeyDown(key, modifiers);
        InjectKeyUp(key, modifiers);
    }

    /// <inheritdoc />
    public void InjectText(string text)
        => Raise(new TextInputEvent { Text = text });

    /// <inheritdoc />
    public void InjectComposition(string text, int start = 0, int length = 0)
        => Raise(new TextEditingEvent { Text = text, Start = start, Length = length });

    /// <inheritdoc />
    public void InjectResize(int width, int height)
        => SetSize(width, height);

    /// <inheritdoc />
    public void InjectCloseRequest()
        => Raise(new CloseRequestEvent());

    /// <inheritdoc />
    public void InjectFocus(bool gained)
    {
        if (IsFocused == gained)
        {
            return;
        }

        IsFocused = gained;
        Raise(new FocusEvent { Gained = gained });
    }

    /// <inheritdoc />
    public void InjectDrop(IReadOnlyList<string> paths, double x = 0, double y = 0)
        => Raise(new FileDropEvent { Paths = paths, X = x, Y = y });

    /// <inheritdoc />
    public void InjectScale(double scale)
    {
        Scale = scale;
        NeedsRedraw = true;
        Raise(new ScaleChangedEvent { Scale = scale });
    }

    private void Raise(WindowEvent windowEvent)
    {
        if (!IsClosed)
        {
            EventReceived?.Invoke(windowEvent);
        }
    }
}
