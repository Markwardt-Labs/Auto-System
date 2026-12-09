namespace Markwardt.ControlScript;

/// <summary>
/// The grid position of a child.
/// </summary>
/// <param name="Node">The child.</param>
/// <param name="Row">The first row.</param>
/// <param name="Column">The first column.</param>
/// <param name="ColumnSpan">The number of columns covered.</param>
/// <param name="RowSpan">The number of rows covered.</param>
internal sealed record GridCell(SceneNode Node, int Row, int Column, int ColumnSpan, int RowSpan);
