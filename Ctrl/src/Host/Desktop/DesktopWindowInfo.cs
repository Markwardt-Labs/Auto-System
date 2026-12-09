namespace Markwardt.ControlScript;

/// <summary>
/// A window of another application as a backend reports it.
/// </summary>
internal sealed record DesktopWindowInfo
{
    /// <summary>
    /// Gets the window identifier, such as <c>0x04200003</c> on X11.
    /// </summary>
    public required string Identifier { get; init; }

    /// <summary>
    /// Gets the title.
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Gets the application name, the window class on X11.
    /// </summary>
    public string ApplicationName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the owning process id, or 0 when unknown.
    /// </summary>
    public int ProcessId { get; init; }

    /// <summary>
    /// Gets the horizontal position in desktop space.
    /// </summary>
    public int X { get; init; }

    /// <summary>
    /// Gets the vertical position in desktop space.
    /// </summary>
    public int Y { get; init; }

    /// <summary>
    /// Gets the width.
    /// </summary>
    public int Width { get; init; }

    /// <summary>
    /// Gets the height.
    /// </summary>
    public int Height { get; init; }

    /// <summary>
    /// Gets whether the window has the focus.
    /// </summary>
    public bool IsFocused { get; init; }

    /// <summary>
    /// Gets whether the window is minimized.
    /// </summary>
    public bool IsMinimized { get; init; }

    /// <summary>
    /// Gets whether the window is maximized.
    /// </summary>
    public bool IsMaximized { get; init; }
}
