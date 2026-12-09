namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a splitter: two panes that fill the container, divided by <c>Ratio</c> around a divider strip.
/// </summary>
internal sealed class SplitterLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        bool horizontal = IsHorizontal(node);
        double thickness = context.Geometry.SplitterThickness(node);
        double main = thickness;
        double cross = 0;
        foreach (SceneNode pane in context.InFlowChildren(node).Take(2))
        {
            SceneSize size = context.Measure(pane, contentWidth, contentHeight);
            main += horizontal ? size.Width : size.Height;
            cross = Math.Max(cross, horizontal ? size.Height : size.Width);
        }

        return horizontal ? new SceneSize(contentWidth ?? main, contentHeight ?? cross) : new SceneSize(contentWidth ?? cross, contentHeight ?? main);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        SceneNode[] panes = [.. context.InFlowChildren(node).Take(2)];
        bool horizontal = IsHorizontal(node);
        double thickness = context.Geometry.SplitterThickness(node);
        double ratio = Math.Clamp(node.Properties.Get("Ratio", 0.5), 0, 1);
        double total = Math.Max(0, (horizontal ? contentBox.Width : contentBox.Height) - thickness);
        double first = panes.Length == 1 ? total + thickness : total * ratio;
        for (int index = 0; index < panes.Length; index++)
        {
            double start = index == 0 ? 0 : first + thickness;
            double length = index == 0 ? first : total - first;
            SceneRect frame = horizontal
                ? new SceneRect(contentBox.X + start, contentBox.Y, length, contentBox.Height)
                : new SceneRect(contentBox.X, contentBox.Y + start, contentBox.Width, length);
            context.Arrange(panes[index], frame);
        }
    }

    private bool IsHorizontal(SceneNode node)
        => node.Properties.Get("Orientation", SceneOrientation.Horizontal) == SceneOrientation.Horizontal;
}
