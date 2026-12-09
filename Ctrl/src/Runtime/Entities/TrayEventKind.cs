namespace Markwardt.ControlScript;

/// <summary>
/// The kinds of tray event.
/// </summary>
internal enum TrayEventKind
{
    /// <summary>
    /// The primary activation.
    /// </summary>
    Click,

    /// <summary>
    /// The secondary activation.
    /// </summary>
    RightClick,

    /// <summary>
    /// The wheel over the icon.
    /// </summary>
    Scroll,

    /// <summary>
    /// A menu entry was activated.
    /// </summary>
    MenuItem,
}
