namespace Markwardt.ControlScript;

/// <summary>
/// The result of laying text out: its lines and total size.
/// </summary>
/// <param name="Lines">The lines from top to bottom.</param>
/// <param name="Size">The widest line and the total height.</param>
/// <param name="LineHeight">The height of one line.</param>
internal readonly record struct TextLayoutResult(IReadOnlyList<SceneTextLine> Lines, SceneSize Size, double LineHeight);
