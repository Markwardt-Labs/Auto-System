namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a window: a docked menu bar above a column that fills the rest.
/// </summary>
/// <param name="flex">The flex layout engine.</param>
internal sealed class WindowLayout(IFlexEngine flex) : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        SceneNode? bar = FindBar(node);
        double barHeight = bar is null ? 0 : context.Geometry.MenuBarHeight(bar);
        SceneInsets client = context.Geometry.ClientInsets(node);
        SceneSize body = flex.Measure(node, SceneFlexDirection.Column, contentWidth is null ? null : Math.Max(0, contentWidth.Value - client.Horizontal), contentHeight is null ? null : Math.Max(0, contentHeight.Value - barHeight - client.Vertical), false, context);
        return new SceneSize(contentWidth ?? body.Width + client.Horizontal, contentHeight ?? body.Height + barHeight + client.Vertical);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        SceneNode? bar = FindBar(node);
        double barHeight = 0;
        if (bar is not null)
        {
            barHeight = context.Geometry.MenuBarHeight(bar);
            context.Arrange(bar, new SceneRect(contentBox.X, contentBox.Y, contentBox.Width, barHeight));
        }

        SceneRect body = new SceneRect(contentBox.X, contentBox.Y + barHeight, contentBox.Width, Math.Max(0, contentBox.Height - barHeight)).Deflate(context.Geometry.ClientInsets(node));
        flex.Arrange(node, SceneFlexDirection.Column, body, false, context);
    }

    private SceneNode? FindBar(SceneNode node)
        => node.Children.FirstOrDefault(child => child.Kind == SceneWidgetKind.MenuBar && child.Visible);
}
