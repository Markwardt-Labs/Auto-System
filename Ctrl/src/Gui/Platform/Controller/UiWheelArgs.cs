namespace Markwardt.ControlScript;

/// <summary>
/// The payload of a wheel event delivered to a node.
/// </summary>
internal sealed record UiWheelArgs
{
    /// <summary>
    /// Gets the horizontal pointer position relative to the node's border box.
    /// </summary>
    public required double X { get; init; }

    /// <summary>
    /// Gets the vertical pointer position relative to the node's border box.
    /// </summary>
    public required double Y { get; init; }

    /// <summary>
    /// Gets the horizontal scroll in notches, positive to the right.
    /// </summary>
    public required double DeltaX { get; init; }

    /// <summary>
    /// Gets the vertical scroll in notches, positive scrolling the content up.
    /// </summary>
    public required double DeltaY { get; init; }

    /// <summary>
    /// Gets the held modifiers.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }
}
