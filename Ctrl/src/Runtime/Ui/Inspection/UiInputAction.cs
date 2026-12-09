namespace Markwardt.ControlScript;

/// <summary>
/// One input action for <see cref="IUiInspector.Input"/>: a node addressed by name, path or text, and what to do to it.
/// </summary>
internal sealed record UiInputAction
{
    /// <summary>
    /// Gets what to do.
    /// </summary>
    public required UiInputKind Kind { get; init; }

    /// <summary>
    /// Gets the node: a <c>Name</c>, a path such as <c>Window/Column[0]/Button[1]</c>, or displayed text. Optional for keys.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    /// Gets the text to type, or the value to select or set.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// Gets whether typing replaces what the node holds.
    /// </summary>
    public bool Replace { get; init; } = true;

    /// <summary>
    /// Gets the key of a key action.
    /// </summary>
    public Key Key { get; init; }

    /// <summary>
    /// Gets the modifiers held during a click, key or scroll.
    /// </summary>
    public ModifierKey Modifiers { get; init; }

    /// <summary>
    /// Gets the horizontal scroll in notches.
    /// </summary>
    public double DeltaX { get; init; }

    /// <summary>
    /// Gets the vertical scroll in notches.
    /// </summary>
    public double DeltaY { get; init; }
}
