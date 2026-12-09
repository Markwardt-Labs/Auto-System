namespace Markwardt.ControlScript;

/// <summary>
/// What a point of an undecorated window does when pressed.
/// </summary>
internal enum WindowHitArea
{
    /// <summary>Ordinary content that receives pointer input.</summary>
    Normal,
    /// <summary>A drag region that moves the window.</summary>
    Draggable,
    /// <summary>The top left corner resizes.</summary>
    ResizeTopLeft,
    /// <summary>The top edge resizes.</summary>
    ResizeTop,
    /// <summary>The top right corner resizes.</summary>
    ResizeTopRight,
    /// <summary>The right edge resizes.</summary>
    ResizeRight,
    /// <summary>The bottom right corner resizes.</summary>
    ResizeBottomRight,
    /// <summary>The bottom edge resizes.</summary>
    ResizeBottom,
    /// <summary>The bottom left corner resizes.</summary>
    ResizeBottomLeft,
    /// <summary>The left edge resizes.</summary>
    ResizeLeft,
}
