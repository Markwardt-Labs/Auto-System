namespace Markwardt.ControlScript;

/// <summary>
/// The pointer interaction that is in progress between a press and the matching release.
/// </summary>
internal enum WindowDragKind
{
    /// <summary>No interaction.</summary>
    None,
    /// <summary>A slider thumb is dragged.</summary>
    Slider,
    /// <summary>A vertical scroll bar thumb is dragged.</summary>
    ScrollVertical,
    /// <summary>A horizontal scroll bar thumb is dragged.</summary>
    ScrollHorizontal,
    /// <summary>A splitter divider is dragged.</summary>
    Splitter,
    /// <summary>A text selection is extended.</summary>
    Text,
}
