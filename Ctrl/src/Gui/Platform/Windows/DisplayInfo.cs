namespace Markwardt.ControlScript;

/// <summary>
/// One display of the desktop.
/// </summary>
internal sealed record DisplayInfo
{
    /// <summary>
    /// Gets the display name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the left edge in desktop space.
    /// </summary>
    public required int X { get; init; }

    /// <summary>
    /// Gets the top edge in desktop space.
    /// </summary>
    public required int Y { get; init; }

    /// <summary>
    /// Gets the width in logical pixels.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    /// Gets the height in logical pixels.
    /// </summary>
    public required int Height { get; init; }

    /// <summary>
    /// Gets the content scale of the display.
    /// </summary>
    public required double Scale { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is the primary display.
    /// </summary>
    public required bool IsPrimary { get; init; }
}
