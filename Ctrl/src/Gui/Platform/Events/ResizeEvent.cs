namespace Markwardt.ControlScript;

/// <summary>
/// The window size changed.
/// </summary>
internal sealed record ResizeEvent : WindowEvent
{
    /// <summary>
    /// Gets the new logical width.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    /// Gets the new logical height.
    /// </summary>
    public required int Height { get; init; }
}
