namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a virtualized list: realized rows are placed by their item index, with the vertical scroll applied.
/// </summary>
internal sealed class ListLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        double height = Math.Min(node.ItemCount * node.GetRowHeight(28), context.Metrics.CollectionMaximumAutoHeight);
        return new SceneSize(contentWidth ?? context.Metrics.CollectionWidth, contentHeight ?? height);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        double rowHeight = node.GetRowHeight(28);
        double total = node.ItemCount * rowHeight;
        node.ContentSize = new SceneSize(contentBox.Width, Math.Max(total, contentBox.Height));
        node.ScrollY = Math.Clamp(node.ScrollY, 0, Math.Max(0, total - contentBox.Height));
        int ordinal = 0;
        foreach (SceneNode row in node.Children.Where(child => child.Visible && child.Kind == SceneWidgetKind.ListItem))
        {
            int index = row.GetRowIndex(ordinal++);
            context.Arrange(row, new SceneRect(contentBox.X, contentBox.Y + (index * rowHeight) - node.ScrollY, contentBox.Width, rowHeight));
        }
    }
}
