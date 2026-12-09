namespace Markwardt.ControlScript;

/// <summary>
/// What a screenshot should show.
/// </summary>
internal sealed record DesktopCaptureRequest
{
    /// <summary>
    /// Gets the window to capture, or <see langword="null" /> for the desktop.
    /// </summary>
    public string? Window { get; init; }

    /// <summary>
    /// Gets the region's x relative to the window or the desktop, or <see langword="null" />.
    /// </summary>
    public int? X { get; init; }

    /// <summary>
    /// Gets the region's y relative to the window or the desktop, or <see langword="null" />.
    /// </summary>
    public int? Y { get; init; }

    /// <summary>
    /// Gets the region's width, or <see langword="null" /> for everything to the right edge.
    /// </summary>
    public int? Width { get; init; }

    /// <summary>
    /// Gets the region's height, or <see langword="null" /> for everything to the bottom edge.
    /// </summary>
    public int? Height { get; init; }

    /// <summary>
    /// Gets whether any region field is set.
    /// </summary>
    public bool HasRegion => X is not null || Y is not null || Width is not null || Height is not null;
}
