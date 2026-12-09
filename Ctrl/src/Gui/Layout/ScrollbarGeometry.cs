namespace Markwardt.ControlScript;

/// <summary>
/// The scroll bar tracks and thumbs of a scrollable node, relative to its border box. A bar that is not shown is null.
/// </summary>
/// <param name="VerticalTrack">The vertical track.</param>
/// <param name="VerticalThumb">The vertical thumb.</param>
/// <param name="HorizontalTrack">The horizontal track.</param>
/// <param name="HorizontalThumb">The horizontal thumb.</param>
internal sealed record ScrollbarGeometry(SceneRect? VerticalTrack, SceneRect? VerticalThumb, SceneRect? HorizontalTrack, SceneRect? HorizontalThumb);
