namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a tab view: a header strip and the content of the selected tab.
/// </summary>
internal sealed class TabViewLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        double header = context.Geometry.TabHeaderHeight(node);
        IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> headers = context.Geometry.TabHeaderRects(node);
        double headerWidth = headers.Count == 0 ? 0 : headers[^1].Value.Right - node.Computed.ContentInsets.Left;
        SceneNode? selected = Selected(node);
        SceneSize body = selected is null ? default : context.Measure(selected, contentWidth, contentHeight is null ? null : Math.Max(0, contentHeight.Value - header), contentWidth);
        return new SceneSize(contentWidth ?? Math.Max(headerWidth, body.Width), contentHeight ?? header + body.Height);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        double header = context.Geometry.TabHeaderHeight(node);
        SceneNode? selected = Selected(node);
        if (selected is not null)
        {
            context.Arrange(selected, new SceneRect(contentBox.X, contentBox.Y + header, contentBox.Width, Math.Max(0, contentBox.Height - header)));
        }
    }

    private SceneNode? Selected(SceneNode node)
    {
        SceneNode[] tabs = [.. node.Children.Where(child => child.Kind == SceneWidgetKind.Tab && child.Visible)];
        int index = node.Properties.Get("SelectedIndex", 0);
        return index >= 0 && index < tabs.Length ? tabs[index] : null;
    }
}
