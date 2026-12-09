namespace Markwardt.ControlScript;

/// <summary>
/// A <c>shortcut</c> of a window or menu item: a key combination that runs a handler while the window is focused.
/// </summary>
internal sealed record ShortcutBinding
{
    /// <summary>
    /// Gets the key.
    /// </summary>
    public required Key Key { get; init; }

    /// <summary>
    /// Gets the modifiers that must be held, exactly.
    /// </summary>
    public required ModifierKey Modifiers { get; init; }

    /// <summary>
    /// Gets the action.
    /// </summary>
    public required IScriptCallable Action { get; init; }

    /// <summary>
    /// Gets the node that owns the shortcut, such as a menu item whose <c>Enabled</c> also disables the key, or the window root.
    /// </summary>
    public required SceneNode Owner { get; init; }
}
