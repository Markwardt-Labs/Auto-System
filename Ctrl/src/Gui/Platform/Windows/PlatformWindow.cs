namespace Markwardt.ControlScript;

/// <summary>
/// One window of a platform. All members must be used from the thread that pumps the platform's events.
/// </summary>
internal interface IPlatformWindow : IDisposable
{
    /// <summary>
    /// Occurs for every input or window event, in order, while the platform pumps events.
    /// </summary>
    event Action<WindowEvent>? EventReceived;

    /// <summary>
    /// Gets the platform specific window identifier.
    /// </summary>
    uint Id { get; }

    /// <summary>
    /// Gets the window kind.
    /// </summary>
    WindowKind Kind { get; }

    /// <summary>
    /// Gets a value indicating whether the window has been destroyed.
    /// </summary>
    bool IsClosed { get; }

    /// <summary>
    /// Gets a value indicating whether the desktop draws the window frame.
    /// </summary>
    bool Decorated { get; }

    /// <summary>
    /// Gets a value indicating whether the user can resize the window.
    /// </summary>
    bool Resizable { get; }

    /// <summary>
    /// Gets the window title.
    /// </summary>
    string Title { get; }

    /// <summary>
    /// Gets the logical width.
    /// </summary>
    int Width { get; }

    /// <summary>
    /// Gets the logical height.
    /// </summary>
    int Height { get; }

    /// <summary>
    /// Gets the high-DPI scale: the number of pixels of a presented bitmap per logical pixel.
    /// </summary>
    double Scale { get; }

    /// <summary>
    /// Gets a value indicating whether the window is minimized.
    /// </summary>
    bool IsMinimized { get; }

    /// <summary>
    /// Gets a value indicating whether the window is maximized.
    /// </summary>
    bool IsMaximized { get; }

    /// <summary>
    /// Gets a value indicating whether the window has keyboard focus.
    /// </summary>
    bool IsFocused { get; }

    /// <summary>
    /// Gets a value indicating whether a redraw was requested and not yet presented.
    /// </summary>
    bool NeedsRedraw { get; }

    /// <summary>
    /// Sets the handler that classifies points of an undecorated window as drag regions and resize borders.
    /// </summary>
    /// <param name="hitTest">The handler, or null to clear it.</param>
    void SetHitTest(IWindowHitTest? hitTest);

    /// <summary>
    /// Sets the title.
    /// </summary>
    /// <param name="title">The title.</param>
    void SetTitle(string title);

    /// <summary>
    /// Resizes the window.
    /// </summary>
    /// <param name="width">The logical width.</param>
    /// <param name="height">The logical height.</param>
    void SetSize(int width, int height);

    /// <summary>
    /// Sets the size limits.
    /// </summary>
    /// <param name="minimumWidth">The smallest width, or null.</param>
    /// <param name="minimumHeight">The smallest height, or null.</param>
    /// <param name="maximumWidth">The largest width, or null.</param>
    /// <param name="maximumHeight">The largest height, or null.</param>
    void SetSizeLimits(int? minimumWidth, int? minimumHeight, int? maximumWidth, int? maximumHeight);

    /// <summary>
    /// Sets whether the user can resize the window.
    /// </summary>
    /// <param name="resizable">True to allow it.</param>
    void SetResizable(bool resizable);

    /// <summary>
    /// Sets whether the desktop draws the window frame.
    /// </summary>
    /// <param name="decorated">True for a frame.</param>
    void SetDecorated(bool decorated);

    /// <summary>
    /// Sets whether the window stays above others.
    /// </summary>
    /// <param name="alwaysOnTop">True to keep it on top.</param>
    void SetAlwaysOnTop(bool alwaysOnTop);

    /// <summary>
    /// Sets fullscreen mode.
    /// </summary>
    /// <param name="fullScreen">True for fullscreen.</param>
    void SetFullScreen(bool fullScreen);

    /// <summary>
    /// Sets the window icon.
    /// </summary>
    /// <param name="path">The path of an image, or null to leave the icon alone.</param>
    void SetIcon(string? path);

    /// <summary>
    /// Sets the mouse cursor shape shown over the window.
    /// </summary>
    /// <param name="cursor">The shape.</param>
    void SetCursor(SceneCursorShape cursor);

    /// <summary>
    /// Minimizes the window.
    /// </summary>
    void Minimize();

    /// <summary>
    /// Maximizes the window.
    /// </summary>
    void Maximize();

    /// <summary>
    /// Restores the window from minimized or maximized.
    /// </summary>
    void Restore();

    /// <summary>
    /// Raises the window and asks for keyboard focus, which the desktop may refuse.
    /// </summary>
    void Focus();

    /// <summary>
    /// Starts delivering text and IME composition events.
    /// </summary>
    void StartTextInput();

    /// <summary>
    /// Stops delivering text and IME composition events.
    /// </summary>
    void StopTextInput();

    /// <summary>
    /// Tells the input method where the text caret is so candidate windows appear next to it.
    /// </summary>
    /// <param name="x">The left edge in logical pixels.</param>
    /// <param name="y">The top edge in logical pixels.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    void SetTextInputArea(int x, int y, int width, int height);

    /// <summary>
    /// Marks the window as needing a redraw.
    /// </summary>
    void RequestRedraw();

    /// <summary>
    /// Shows a rendered frame in the window and clears <see cref="NeedsRedraw" />. The bitmap is copied, so the caller keeps ownership.
    /// </summary>
    /// <param name="bitmap">The frame, normally <c>Width * Scale</c> by <c>Height * Scale</c> pixels in Rgba8888 premultiplied form.</param>
    void Present(SKBitmap bitmap);

    /// <summary>
    /// Reads back what the window currently shows.
    /// </summary>
    /// <returns>A new bitmap the caller disposes, or null when nothing was presented yet.</returns>
    SKBitmap? Capture();

    /// <summary>
    /// Destroys the window immediately, without raising a close request.
    /// </summary>
    void Close();
}
