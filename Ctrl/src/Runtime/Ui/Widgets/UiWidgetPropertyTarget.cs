namespace Markwardt.ControlScript;

/// <summary>
/// Where the value of a widget property is stored when it is applied to a scene node.
/// </summary>
internal enum UiWidgetPropertyTarget
{
    /// <summary>The property bag of the node (style properties and widget properties).</summary>
    Scene,
    /// <summary>The primary text of the node.</summary>
    Text,
    /// <summary>The visibility flag.</summary>
    Visible,
    /// <summary>The enabled flag.</summary>
    Enabled,
    /// <summary>The selected flag.</summary>
    Selected,
    /// <summary>The tooltip text.</summary>
    Tooltip,
    /// <summary>The focusable flag.</summary>
    Focusable,
    /// <summary>The explicit tab order.</summary>
    TabIndex,
    /// <summary>The window drag region flag.</summary>
    WindowDrag,
    /// <summary>The node name.</summary>
    Name,
    /// <summary>The list of styles.</summary>
    Style,
    /// <summary>The horizontal scroll offset.</summary>
    ScrollX,
    /// <summary>The vertical scroll offset.</summary>
    ScrollY,
    /// <summary>A script value kept beside the node (a function or a list of items) that the builder interprets.</summary>
    Script,
}
