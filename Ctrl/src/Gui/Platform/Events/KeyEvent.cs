namespace Markwardt.ControlScript;

/// <summary>
/// A key was pressed or released.
/// </summary>
internal sealed record KeyEvent : WindowEvent
{
    /// <summary>
    /// Gets the key.
    /// </summary>
    public required Key Key { get; init; }

    /// <summary>
    /// Gets a flag that is true for a press, false for a release.
    /// </summary>
    public required bool Pressed { get; init; }

    /// <summary>
    /// Gets a flag that is true for an automatic repeat of a held key.
    /// </summary>
    public required bool Repeat { get; init; }

    /// <summary>
    /// Gets the held modifiers.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }
}
