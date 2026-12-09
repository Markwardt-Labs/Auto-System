namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a grid: children flow into <c>Columns</c> columns, honoring <c>ColumnSpan</c> and <c>RowSpan</c>.
/// </summary>
internal sealed class GridLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        GridPlan plan = Plan(node, contentWidth, contentHeight, context);
        double width = contentWidth ?? plan.ColumnWidths.Sum() + (node.Computed.ColumnGap * Math.Max(0, plan.ColumnWidths.Length - 1));
        double height = contentHeight ?? plan.RowHeights.Sum() + (node.Computed.RowGap * Math.Max(0, plan.RowHeights.Length - 1));
        return new SceneSize(width, height);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        ComputedStyle style = node.Computed;
        GridPlan plan = Plan(node, contentBox.Width, contentBox.Height, context);
        double[] columnX = Offsets(plan.ColumnWidths, style.ColumnGap);
        double[] rowY = Offsets(plan.RowHeights, style.RowGap);
        foreach (GridCell cell in plan.Cells)
        {
            ComputedStyle childStyle = cell.Node.Computed;
            SceneInsets margin = childStyle.Margin;
            double cellWidth = Span(plan.ColumnWidths, cell.Column, cell.ColumnSpan, style.ColumnGap);
            double cellHeight = Span(plan.RowHeights, cell.Row, cell.RowSpan, style.RowGap);
            double availableWidth = Math.Max(0, cellWidth - margin.Horizontal);
            double availableHeight = Math.Max(0, cellHeight - margin.Vertical);
            SceneAlignment align = childStyle.AlignSelf ?? style.Align;
            double? fixedHeight = align == SceneAlignment.Stretch && childStyle.Height.IsAutomatic && childStyle.AspectRatio <= 0 ? availableHeight : null;
            double? fixedWidth = childStyle.Width.IsAutomatic && childStyle.AspectRatio <= 0 ? availableWidth : null;
            SceneSize size = context.Measure(cell.Node, availableWidth, availableHeight, fixedWidth, fixedHeight);
            double offsetY = align switch
            {
                SceneAlignment.Center => (availableHeight - size.Height) / 2,
                SceneAlignment.End => availableHeight - size.Height,
                _ => 0,
            };

            context.Arrange(cell.Node, new SceneRect(contentBox.X + columnX[cell.Column] + margin.Left, contentBox.Y + rowY[cell.Row] + margin.Top + offsetY, size.Width, size.Height));
        }
    }

    private double[] Offsets(double[] sizes, double gap)
    {
        double[] result = new double[sizes.Length];
        double position = 0;
        for (int index = 0; index < sizes.Length; index++)
        {
            result[index] = position;
            position += sizes[index] + gap;
        }

        return result;
    }

    private double Span(double[] sizes, int start, int span, double gap)
    {
        double total = 0;
        for (int index = start; index < Math.Min(sizes.Length, start + span); index++)
        {
            total += sizes[index];
        }

        return total + (gap * (Math.Min(sizes.Length, start + span) - start - 1));
    }

    private GridPlan Plan(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        ComputedStyle style = node.Computed;
        (List<SceneLength> tracks, bool equal) = ReadColumns(node);
        int columnCount = tracks.Count;
        List<GridCell> cells = [];
        HashSet<(int, int)> occupied = [];
        int row = 0;
        int column = 0;
        foreach (SceneNode child in context.InFlowChildren(node))
        {
            int columnSpan = Math.Clamp(child.Properties.Get("ColumnSpan", 1), 1, columnCount);
            int rowSpan = Math.Max(1, child.Properties.Get("RowSpan", 1));
            while (!Fits(occupied, row, column, columnSpan, rowSpan, columnCount))
            {
                column++;
                if (column + columnSpan > columnCount)
                {
                    column = 0;
                    row++;
                }
            }

            for (int r = row; r < row + rowSpan; r++)
            {
                for (int c = column; c < column + columnSpan; c++)
                {
                    occupied.Add((r, c));
                }
            }

            cells.Add(new GridCell(child, row, column, columnSpan, rowSpan));
            column += columnSpan;
            if (column >= columnCount)
            {
                column = 0;
                row++;
            }
        }

        int rowCount = cells.Count == 0 ? 0 : cells.Max(cell => cell.Row + cell.RowSpan);
        double[] widths = ColumnWidths(tracks, equal, cells, style, contentWidth, contentHeight, context);
        double[] heights = new double[rowCount];
        foreach (GridCell cell in cells.OrderBy(cell => cell.RowSpan))
        {
            SceneInsets margin = cell.Node.Computed.Margin;
            double cellWidth = Span(widths, cell.Column, cell.ColumnSpan, style.ColumnGap);
            double? fixedWidth = cell.Node.Computed.Width.IsAutomatic && cell.Node.Computed.AspectRatio <= 0 ? Math.Max(0, cellWidth - margin.Horizontal) : null;
            double needed = context.Measure(cell.Node, cellWidth, contentHeight, fixedWidth).Height + margin.Vertical;
            double have = Span(heights, cell.Row, cell.RowSpan, style.RowGap);
            if (needed > have)
            {
                heights[cell.Row + cell.RowSpan - 1] += needed - have;
            }
        }

        return new GridPlan(cells, widths, heights);
    }

    private double[] ColumnWidths(List<SceneLength> tracks, bool equal, List<GridCell> cells, ComputedStyle style, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        int count = tracks.Count;
        double[] widths = new double[count];
        double gaps = style.ColumnGap * (count - 1);
        double[] natural = new double[count];
        foreach (GridCell cell in cells.Where(cell => cell.ColumnSpan == 1))
        {
            SceneInsets margin = cell.Node.Computed.Margin;
            natural[cell.Column] = Math.Max(natural[cell.Column], context.Measure(cell.Node, contentWidth, contentHeight).Width + margin.Horizontal);
        }

        if (equal)
        {
            double each = contentWidth is null ? natural.DefaultIfEmpty(0).Max() : Math.Max(0, (contentWidth.Value - gaps) / count);
            Array.Fill(widths, each);
            return widths;
        }

        double fixedTotal = 0;
        int autos = 0;
        for (int index = 0; index < count; index++)
        {
            double? resolved = tracks[index].Resolve(contentWidth);
            if (resolved is null)
            {
                autos++;
                widths[index] = natural[index];
            }
            else
            {
                widths[index] = resolved.Value;
            }

            fixedTotal += widths[index];
        }

        if (contentWidth is not null && autos > 0)
        {
            double free = contentWidth.Value - gaps - fixedTotal;
            if (free > 0)
            {
                for (int index = 0; index < count; index++)
                {
                    if (tracks[index].IsAutomatic)
                    {
                        widths[index] += free / autos;
                    }
                }
            }
        }

        return widths;
    }

    private (List<SceneLength> Tracks, bool Equal) ReadColumns(SceneNode node)
    {
        if (!node.Properties.TryGet("Columns", out object? raw) || raw is null)
        {
            return ([default], true);
        }

        if (raw is IEnumerable list and not string)
        {
            List<SceneLength> tracks = [];
            foreach (object? item in list)
            {
                tracks.Add(item switch
                {
                    SceneLength length => length,
                    string text when text.EndsWith('%') && double.TryParse(text.AsSpan(0, text.Length - 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double percent) => SceneLength.OfPercent(percent),
                    string => default,
                    null => default,
                    _ => Convert.ToDouble(item, System.Globalization.CultureInfo.InvariantCulture),
                });
            }

            return (tracks.Count == 0 ? [default] : tracks, false);
        }

        int count = Math.Max(1, Convert.ToInt32(raw, System.Globalization.CultureInfo.InvariantCulture));
        return ([.. Enumerable.Repeat(default(SceneLength), count)], true);
    }

    private bool Fits(HashSet<(int, int)> occupied, int row, int column, int columnSpan, int rowSpan, int columnCount)
    {
        if (column + columnSpan > columnCount)
        {
            return false;
        }

        for (int r = row; r < row + rowSpan; r++)
        {
            for (int c = column; c < column + columnSpan; c++)
            {
                if (occupied.Contains((r, c)))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
