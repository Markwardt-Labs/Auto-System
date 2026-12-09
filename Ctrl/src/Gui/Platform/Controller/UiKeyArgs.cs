namespace Markwardt.ControlScript;

/// <summary>
/// The payload of a key event delivered to a node.
/// </summary>
internal sealed record UiKeyArgs
{
    /// <summary>
    /// Gets the key.
    /// </summary>
    public required Key Key { get; init; }

    /// <summary>
    /// Gets the held modifiers.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is an automatic repeat of a held key.
    /// </summary>
    public required bool Repeat { get; init; }
}
