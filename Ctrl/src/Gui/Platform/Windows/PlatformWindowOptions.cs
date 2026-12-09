namespace Markwardt.ControlScript;

/// <summary>
/// The settings a platform window is created with. The position is never given: the window system decides.
/// </summary>
internal sealed record PlatformWindowOptions
{
    /// <summary>
    /// Gets the window title.
    /// </summary>
    public string Title { get; init; } = "ctrl";

    /// <summary>
    /// Gets the logical width.
    /// </summary>
    public int Width { get; init; } = 640;

    /// <summary>
    /// Gets the logical height.
    /// </summary>
    public int Height { get; init; } = 480;

    /// <summary>
    /// Gets the smallest logical width, or null for no limit.
    /// </summary>
    public int? MinimumWidth { get; init; }

    /// <summary>
    /// Gets the smallest logical height, or null for no limit.
    /// </summary>
    public int? MinimumHeight { get; init; }

    /// <summary>
    /// Gets the largest logical width, or null for no limit.
    /// </summary>
    public int? MaximumWidth { get; init; }

    /// <summary>
    /// Gets the largest logical height, or null for no limit.
    /// </summary>
    public int? MaximumHeight { get; init; }

    /// <summary>
    /// Gets a value indicating whether the user can resize the window.
    /// </summary>
    public bool Resizable { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether the desktop draws the title bar and borders.
    /// </summary>
    public bool Decorated { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether the window has a transparent background, which needs a compositor.
    /// </summary>
    public bool Transparent { get; init; }

    /// <summary>
    /// Gets a value indicating whether the window stays above others.
    /// </summary>
    public bool AlwaysOnTop { get; init; }

    /// <summary>
    /// Gets a value indicating whether the window starts fullscreen.
    /// </summary>
    public bool FullScreen { get; init; }

    /// <summary>
    /// Gets the window kind.
    /// </summary>
    public WindowKind Kind { get; init; } = WindowKind.Normal;

    /// <summary>
    /// Gets the path of the window icon image, or null.
    /// </summary>
    public string? IconPath { get; init; }

    /// <summary>
    /// Gets the owning window of a dialog or popup, or null.
    /// </summary>
    public IPlatformWindow? Parent { get; init; }
}
