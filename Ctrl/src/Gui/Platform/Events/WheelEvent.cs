namespace Markwardt.ControlScript;

/// <summary>
/// The wheel or a touch pad scrolled.
/// </summary>
internal sealed record WheelEvent : WindowEvent
{
    /// <summary>
    /// Gets the horizontal pointer coordinate.
    /// </summary>
    public required double X { get; init; }

    /// <summary>
    /// Gets the vertical pointer coordinate.
    /// </summary>
    public required double Y { get; init; }

    /// <summary>
    /// Gets the horizontal scroll in notches, positive to the right.
    /// </summary>
    public required double DeltaX { get; init; }

    /// <summary>
    /// Gets the vertical scroll in notches, positive away from the user, which scrolls content up.
    /// </summary>
    public required double DeltaY { get; init; }

    /// <summary>
    /// Gets the held modifiers.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }
}
