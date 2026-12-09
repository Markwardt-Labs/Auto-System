namespace Markwardt.ControlScript;

/// <summary>
/// The payload of a pointer event delivered to a node.
/// </summary>
internal sealed record UiPointerArgs
{
    /// <summary>
    /// Gets the horizontal position relative to the node's border box.
    /// </summary>
    public required double X { get; init; }

    /// <summary>
    /// Gets the vertical position relative to the node's border box.
    /// </summary>
    public required double Y { get; init; }

    /// <summary>
    /// Gets the horizontal position in the window.
    /// </summary>
    public required double WindowX { get; init; }

    /// <summary>
    /// Gets the vertical position in the window.
    /// </summary>
    public required double WindowY { get; init; }

    /// <summary>
    /// Gets the button involved, <see cref="MouseButton.Left" /> for plain moves.
    /// </summary>
    public required MouseButton Button { get; init; }

    /// <summary>
    /// Gets the number of quick consecutive presses.
    /// </summary>
    public required int ClickCount { get; init; }

    /// <summary>
    /// Gets the held modifiers.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }
}
