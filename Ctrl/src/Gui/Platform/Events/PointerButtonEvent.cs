namespace Markwardt.ControlScript;

/// <summary>
/// A pointer button was pressed or released.
/// </summary>
internal sealed record PointerButtonEvent : WindowEvent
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
    /// Gets the button.
    /// </summary>
    public required MouseButton Button { get; init; }

    /// <summary>
    /// Gets a flag that is true for a press, false for a release.
    /// </summary>
    public required bool Pressed { get; init; }

    /// <summary>
    /// Gets the number of quick consecutive presses including this one.
    /// </summary>
    public required int ClickCount { get; init; }

    /// <summary>
    /// Gets the held modifiers.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }
}
