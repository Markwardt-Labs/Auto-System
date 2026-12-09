namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a scroll view: children flow along the scroll axis without a main axis limit and are shifted by the scroll offsets.
/// </summary>
/// <param name="flex">The flex layout engine.</param>
internal sealed class ScrollLayout(IFlexEngine flex) : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        SceneFlexDirection direction = Direction(node);
        SceneSize natural = flex.Measure(node, direction, contentWidth, contentHeight, true, context);
        return new SceneSize(contentWidth ?? natural.Width, contentHeight ?? natural.Height);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        SceneSize extent = flex.Arrange(node, Direction(node), contentBox, true, context);
        double contentWidth = Math.Max(extent.Width, contentBox.Width);
        double contentHeight = Math.Max(extent.Height, contentBox.Height);
        node.ContentSize = new SceneSize(contentWidth, contentHeight);
        SceneScrollAxis axis = node.Properties.Get("Axis", SceneScrollAxis.Vertical);
        node.ScrollX = axis == SceneScrollAxis.Vertical ? 0 : Math.Clamp(node.ScrollX, 0, Math.Max(0, contentWidth - contentBox.Width));
        node.ScrollY = axis == SceneScrollAxis.Horizontal ? 0 : Math.Clamp(node.ScrollY, 0, Math.Max(0, contentHeight - contentBox.Height));
        foreach (SceneNode child in context.InFlowChildren(node))
        {
            child.Frame = child.Frame.Offset(-node.ScrollX, -node.ScrollY);
        }
    }

    private SceneFlexDirection Direction(SceneNode node)
        => node.Properties.Get("Axis", SceneScrollAxis.Vertical) == SceneScrollAxis.Horizontal ? SceneFlexDirection.Row : SceneFlexDirection.Column;
}
