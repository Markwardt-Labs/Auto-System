namespace Markwardt.ControlScript;

/// <summary>
/// The pointer moved over the window.
/// </summary>
internal sealed record PointerMoveEvent : WindowEvent
{
    /// <summary>
    /// Gets the horizontal logical coordinate.
    /// </summary>
    public required double X { get; init; }

    /// <summary>
    /// Gets the vertical logical coordinate.
    /// </summary>
    public required double Y { get; init; }

    /// <summary>
    /// Gets the held modifiers.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }
}
