namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a virtualized table: column widths from the column nodes, a fixed header strip and realized rows placed by item index.
/// </summary>
internal sealed class TableLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        double rowHeight = node.GetRowHeight(context.Metrics.TableRowHeight);
        double height = Math.Min(context.Geometry.TableHeaderHeight(node) + (node.ItemCount * rowHeight), context.Metrics.CollectionMaximumAutoHeight);
        return new SceneSize(contentWidth ?? context.Metrics.CollectionWidth, contentHeight ?? height);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        double headerHeight = context.Geometry.TableHeaderHeight(node);
        double rowHeight = node.GetRowHeight(context.Metrics.TableRowHeight);
        SceneNode[] columns = [.. node.Children.Where(child => child.Kind == SceneWidgetKind.TableColumn && child.Visible)];
        double[] widths = ColumnWidths(columns, contentBox.Width);
        node.ColumnWidths = widths;
        double totalWidth = widths.Sum();
        double bodyHeight = Math.Max(0, contentBox.Height - headerHeight);
        double total = node.ItemCount * rowHeight;
        node.ContentSize = new SceneSize(Math.Max(totalWidth, contentBox.Width), Math.Max(total, bodyHeight));
        node.ScrollY = Math.Clamp(node.ScrollY, 0, Math.Max(0, total - bodyHeight));
        node.ScrollX = Math.Clamp(node.ScrollX, 0, Math.Max(0, totalWidth - contentBox.Width));
        int ordinal = 0;
        foreach (SceneNode row in node.Children.Where(child => child.Visible && child.Kind == SceneWidgetKind.TableRow))
        {
            int index = row.GetRowIndex(ordinal++);
            context.Arrange(row, new SceneRect(contentBox.X - node.ScrollX, contentBox.Y + headerHeight + (index * rowHeight) - node.ScrollY, totalWidth, rowHeight));
            double x = 0;
            int column = 0;
            foreach (SceneNode cell in row.Children.Where(child => child.Visible && child.Kind == SceneWidgetKind.TableCell))
            {
                double width = column < widths.Length ? widths[column] : 0;
                context.Arrange(cell, new SceneRect(x, 0, width, rowHeight));
                x += width;
                column++;
            }
        }
    }

    private double[] ColumnWidths(SceneNode[] columns, double available)
    {
        double[] widths = new double[columns.Length];
        double fixedTotal = 0;
        int autos = 0;
        for (int index = 0; index < columns.Length; index++)
        {
            double? resolved = columns[index].Computed.Width.Resolve(available);
            if (resolved is null)
            {
                autos++;
            }
            else
            {
                widths[index] = resolved.Value;
                fixedTotal += resolved.Value;
            }
        }

        if (autos > 0)
        {
            double each = Math.Max(0, (available - fixedTotal) / autos);
            for (int index = 0; index < columns.Length; index++)
            {
                if (columns[index].Computed.Width.IsAutomatic)
                {
                    widths[index] = each;
                }
            }
        }

        return widths;
    }
}
