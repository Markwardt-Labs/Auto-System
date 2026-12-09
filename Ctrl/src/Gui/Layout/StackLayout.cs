namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a stack: children overlay each other, positioned horizontally by <c>Align</c> and vertically by <c>Justify</c>.
/// </summary>
internal sealed class StackLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        double width = 0;
        double height = 0;
        foreach (SceneNode child in context.InFlowChildren(node))
        {
            SceneSize size = context.Measure(child, contentWidth, contentHeight);
            width = Math.Max(width, size.Width + child.Computed.Margin.Horizontal);
            height = Math.Max(height, size.Height + child.Computed.Margin.Vertical);
        }

        return new SceneSize(contentWidth ?? width, contentHeight ?? height);
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        ComputedStyle style = node.Computed;
        foreach (SceneNode child in context.InFlowChildren(node))
        {
            ComputedStyle childStyle = child.Computed;
            SceneAlignment align = childStyle.AlignSelf ?? style.Align;
            SceneInsets margin = childStyle.Margin;
            double? fixedWidth = align == SceneAlignment.Stretch && childStyle.Width.IsAutomatic && childStyle.AspectRatio <= 0 ? Math.Max(0, contentBox.Width - margin.Horizontal) : null;
            SceneSize size = context.Measure(child, contentBox.Width, contentBox.Height, fixedWidth);
            double x = align switch
            {
                SceneAlignment.Center => (contentBox.Width - size.Width - margin.Horizontal) / 2,
                SceneAlignment.End => contentBox.Width - size.Width - margin.Horizontal,
                _ => 0,
            };

            double free = contentBox.Height - size.Height - margin.Vertical;
            double y = style.Justify switch
            {
                SceneJustification.Center or SceneJustification.SpaceAround or SceneJustification.SpaceEvenly => free / 2,
                SceneJustification.End => free,
                _ => 0,
            };

            context.Arrange(child, new SceneRect(contentBox.X + x + margin.Left, contentBox.Y + y + margin.Top, size.Width, size.Height));
        }
    }
}
