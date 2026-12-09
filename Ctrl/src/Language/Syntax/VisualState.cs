namespace Markwardt.ControlScript;

/// <summary>
/// A style state block name.
/// </summary>
internal enum VisualState
{
    /// <summary>
    /// The pointer is over the node.
    /// </summary>
    Hover,

    /// <summary>
    /// The pointer is pressed on the node.
    /// </summary>
    Pressed,

    /// <summary>
    /// The node has keyboard focus.
    /// </summary>
    Focused,

    /// <summary>
    /// The node is disabled.
    /// </summary>
    Disabled,

    /// <summary>
    /// The node is selected.
    /// </summary>
    Selected,
}
