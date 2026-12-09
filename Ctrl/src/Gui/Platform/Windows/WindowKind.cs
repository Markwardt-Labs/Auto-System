namespace Markwardt.ControlScript;

/// <summary>
/// The kind of a window (the <c>WindowKind</c> enumeration of the language).
/// </summary>
internal enum WindowKind
{
    /// <summary>Normal.</summary>
    Normal,
    /// <summary>Dialog, modal to its parent.</summary>
    Dialog,
    /// <summary>Popup, borderless and closed when it loses focus.</summary>
    Popup,
    /// <summary>Tool.</summary>
    Tool,
}
