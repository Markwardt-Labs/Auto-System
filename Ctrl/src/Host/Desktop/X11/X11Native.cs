namespace Markwardt.ControlScript;

/// <summary>
/// The few Xlib functions global hotkeys need, loaded from <c>libX11.so.6</c>.
/// </summary>
internal static class X11Native
{
    /// <summary>
    /// The shared library name.
    /// </summary>
    public static readonly string Library = "libX11.so.6";

    /// <summary>
    /// The signature of an Xlib error handler.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <param name="error">The error event.</param>
    /// <returns>Zero.</returns>
    public delegate int ErrorHandler(IntPtr display, IntPtr error);

    /// <summary>
    /// Opens a connection to an X server.
    /// </summary>
    /// <param name="name">The display name, or <see langword="null" /> for <c>DISPLAY</c>.</param>
    /// <returns>The display, or zero when the connection failed.</returns>
    [DllImport("libX11.so.6")]
    public static extern IntPtr XOpenDisplay(string? name);

    /// <summary>
    /// Closes a connection.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <returns>Zero.</returns>
    [DllImport("libX11.so.6")]
    public static extern int XCloseDisplay(IntPtr display);

    /// <summary>
    /// Gets the root window of the default screen.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <returns>The window.</returns>
    [DllImport("libX11.so.6")]
    public static extern IntPtr XDefaultRootWindow(IntPtr display);

    /// <summary>
    /// Converts a key name to a keysym.
    /// </summary>
    /// <param name="name">The key name.</param>
    /// <returns>The keysym, or zero.</returns>
    [DllImport("libX11.so.6")]
    public static extern ulong XStringToKeysym(string name);

    /// <summary>
    /// Finds the keycode of a keysym.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <param name="keysym">The keysym.</param>
    /// <returns>The keycode, or zero.</returns>
    [DllImport("libX11.so.6")]
    public static extern byte XKeysymToKeycode(IntPtr display, ulong keysym);

    /// <summary>
    /// Grabs a key combination.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <param name="keycode">The keycode.</param>
    /// <param name="modifiers">The modifier mask.</param>
    /// <param name="window">The grab window.</param>
    /// <param name="ownerEvents">Whether the window still gets events.</param>
    /// <param name="pointerMode">The pointer mode; 1 is asynchronous.</param>
    /// <param name="keyboardMode">The keyboard mode; 1 is asynchronous.</param>
    /// <returns>An Xlib status.</returns>
    [DllImport("libX11.so.6")]
    public static extern int XGrabKey(IntPtr display, int keycode, uint modifiers, IntPtr window, int ownerEvents, int pointerMode, int keyboardMode);

    /// <summary>
    /// Releases a key grab.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <param name="keycode">The keycode.</param>
    /// <param name="modifiers">The modifier mask.</param>
    /// <param name="window">The grab window.</param>
    /// <returns>An Xlib status.</returns>
    [DllImport("libX11.so.6")]
    public static extern int XUngrabKey(IntPtr display, int keycode, uint modifiers, IntPtr window);

    /// <summary>
    /// Counts the queued events.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <returns>The number of events.</returns>
    [DllImport("libX11.so.6")]
    public static extern int XPending(IntPtr display);

    /// <summary>
    /// Takes the next event off the queue.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <param name="buffer">A buffer of at least 192 bytes.</param>
    /// <returns>Zero.</returns>
    [DllImport("libX11.so.6")]
    public static extern int XNextEvent(IntPtr display, IntPtr buffer);

    /// <summary>
    /// Flushes the output and waits for the server.
    /// </summary>
    /// <param name="display">The display.</param>
    /// <param name="discard">Whether to discard queued events.</param>
    /// <returns>Zero.</returns>
    [DllImport("libX11.so.6")]
    public static extern int XSync(IntPtr display, int discard);

    /// <summary>
    /// Installs an error handler.
    /// </summary>
    /// <param name="handler">The handler, or a null pointer for the default.</param>
    /// <returns>The previous handler.</returns>
    [DllImport("libX11.so.6")]
    public static extern IntPtr XSetErrorHandler(IntPtr handler);
}
