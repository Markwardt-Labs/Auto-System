namespace Markwardt.ControlScript;

/// <summary>
/// The placement of grid children and the sizes of the tracks.
/// </summary>
/// <param name="Cells">The placed children.</param>
/// <param name="ColumnWidths">The column widths.</param>
/// <param name="RowHeights">The row heights.</param>
internal sealed record GridPlan(IReadOnlyList<GridCell> Cells, double[] ColumnWidths, double[] RowHeights);
