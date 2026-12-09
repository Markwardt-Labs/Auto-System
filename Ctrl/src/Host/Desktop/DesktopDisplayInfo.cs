namespace Markwardt.ControlScript;

/// <summary>
/// A display as a backend reports it.
/// </summary>
internal sealed record DesktopDisplayInfo
{
    /// <summary>
    /// Gets the display name, such as <c>HDMI-1</c>.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the origin x in desktop space.
    /// </summary>
    public int X { get; init; }

    /// <summary>
    /// Gets the origin y in desktop space.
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
    /// Gets the scale factor.
    /// </summary>
    public double Scale { get; init; } = 1;

    /// <summary>
    /// Gets whether this is the primary display.
    /// </summary>
    public bool IsPrimary { get; init; }
}
