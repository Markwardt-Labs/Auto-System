namespace Markwardt.ControlScript;

/// <summary>
/// The services a layout algorithm uses during one layout pass: measuring and arranging child nodes, text, images and the fixed metrics.
/// </summary>
internal interface ILayoutContext
{
    /// <summary>
    /// Gets the fixed widget dimensions.
    /// </summary>
    SceneMetrics Metrics { get; }

    /// <summary>
    /// Gets the text layouter.
    /// </summary>
    ITextLayouter Text { get; }

    /// <summary>
    /// Gets the image provider.
    /// </summary>
    IImageProvider Images { get; }

    /// <summary>
    /// Gets the shared widget chrome geometry.
    /// </summary>
    IWidgetGeometry Geometry { get; }

    /// <summary>
    /// Enumerates the children that take part in normal flow: visible, not absolutely positioned and not menu content.
    /// </summary>
    /// <param name="node">The parent node.</param>
    /// <returns>The children in tree order.</returns>
    IEnumerable<SceneNode> InFlowChildren(SceneNode node);

    /// <summary>
    /// Computes the border box size of a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="parentContentWidth">The parent's content width for percentages, or null when indefinite.</param>
    /// <param name="parentContentHeight">The parent's content height for percentages, or null when indefinite.</param>
    /// <param name="fixedWidth">A border box width imposed by the parent, or null.</param>
    /// <param name="fixedHeight">A border box height imposed by the parent, or null.</param>
    /// <returns>The size.</returns>
    SceneSize Measure(SceneNode node, double? parentContentWidth, double? parentContentHeight, double? fixedWidth = null, double? fixedHeight = null);

    /// <summary>
    /// Places a node and lays out its subtree.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="frame">The border box relative to the parent's border box.</param>
    void Arrange(SceneNode node, SceneRect frame);

    /// <summary>
    /// Applies the node's minimum and maximum size to a border box dimension.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="horizontal">True for the width, false for the height.</param>
    /// <param name="value">The size to clamp.</param>
    /// <param name="basis">The parent's content size for percentages, or null.</param>
    /// <returns>The clamped size.</returns>
    double Clamp(SceneNode node, bool horizontal, double value, double? basis);
}

/// <inheritdoc />
internal sealed class LayoutContext(ILayoutAlgorithmSelector algorithms, ITextLayouter text, IImageProvider images, IWidgetGeometry geometry, SceneMetrics metrics) : ILayoutContext
{
    private readonly Dictionary<(SceneNode, double?, double?, double?, double?), SceneSize> cache = [];

    /// <inheritdoc />
    public SceneMetrics Metrics { get; } = metrics;

    /// <inheritdoc />
    public ITextLayouter Text { get; } = text;

    /// <inheritdoc />
    public IImageProvider Images { get; } = images;

    /// <inheritdoc />
    public IWidgetGeometry Geometry { get; } = geometry;

    /// <inheritdoc />
    public IEnumerable<SceneNode> InFlowChildren(SceneNode node)
        => node.Children.Where(child => child.Visible && child.Computed.Position == ScenePositionMode.Relative && child.Kind is not (SceneWidgetKind.MenuBar or SceneWidgetKind.ContextMenu or SceneWidgetKind.TableColumn));

    /// <inheritdoc />
    public SceneSize Measure(SceneNode node, double? parentContentWidth, double? parentContentHeight, double? fixedWidth = null, double? fixedHeight = null)
    {
        (SceneNode, double?, double?, double?, double?) key = (node, parentContentWidth, parentContentHeight, fixedWidth, fixedHeight);
        if (cache.TryGetValue(key, out SceneSize cached))
        {
            return cached;
        }

        ComputedStyle style = node.Computed;
        SceneInsets inset = style.ContentInsets;
        double? width = fixedWidth ?? style.Width.Resolve(parentContentWidth);
        double? height = fixedHeight ?? style.Height.Resolve(parentContentHeight);
        if (style.AspectRatio > 0)
        {
            if (width is not null && height is null)
            {
                height = width / style.AspectRatio;
            }
            else if (height is not null && width is null)
            {
                width = height * style.AspectRatio;
            }
        }

        if (width is null || height is null)
        {
            double? contentWidth = width is null ? null : Math.Max(0, width.Value - inset.Horizontal);
            double? contentHeight = height is null ? null : Math.Max(0, height.Value - inset.Vertical);
            SceneSize content = algorithms.Select(node).MeasureContent(node, contentWidth, contentHeight, this);
            width ??= content.Width + inset.Horizontal;
            height ??= content.Height + inset.Vertical;
        }

        SceneSize result = new(
            Math.Max(inset.Horizontal, Clamp(node, true, width.Value, parentContentWidth)),
            Math.Max(inset.Vertical, Clamp(node, false, height.Value, parentContentHeight)));
        cache[key] = result;
        return result;
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect frame)
    {
        node.Frame = frame;
        node.IsLaidOut = true;
        foreach (SceneNode child in node.Children)
        {
            child.IsLaidOut = false;
            child.Frame = default;
        }

        ComputedStyle style = node.Computed;
        SceneInsets inset = style.ContentInsets;
        SceneRect contentBox = new SceneRect(0, 0, frame.Width, frame.Height).Deflate(inset);
        algorithms.Select(node).Arrange(node, contentBox, this);
        ArrangeAbsolute(node, frame, style);
    }

    /// <inheritdoc />
    public double Clamp(SceneNode node, bool horizontal, double value, double? basis)
    {
        ComputedStyle style = node.Computed;
        double? minimum = (horizontal ? style.MinimumWidth : style.MinimumHeight).Resolve(basis);
        double? maximum = (horizontal ? style.MaximumWidth : style.MaximumHeight).Resolve(basis);
        double result = value;
        if (maximum is not null)
        {
            result = Math.Min(result, maximum.Value);
        }

        if (minimum is not null)
        {
            result = Math.Max(result, minimum.Value);
        }

        return Math.Max(0, result);
    }

    private void ArrangeAbsolute(SceneNode node, SceneRect frame, ComputedStyle style)
    {
        double border = style.BorderWidth;
        SceneRect box = new(border, border, Math.Max(0, frame.Width - (2 * border)), Math.Max(0, frame.Height - (2 * border)));
        foreach (SceneNode child in node.Children.Where(child => child.Visible && child.Computed.Position == ScenePositionMode.Absolute))
        {
            ComputedStyle cs = child.Computed;
            double? left = cs.Left.Resolve(box.Width);
            double? right = cs.Right.Resolve(box.Width);
            double? top = cs.Top.Resolve(box.Height);
            double? bottom = cs.Bottom.Resolve(box.Height);
            double? width = cs.Width.Resolve(box.Width);
            double? height = cs.Height.Resolve(box.Height);
            if (width is null && left is not null && right is not null)
            {
                width = Math.Max(0, box.Width - left.Value - right.Value - cs.Margin.Horizontal);
            }

            if (height is null && top is not null && bottom is not null)
            {
                height = Math.Max(0, box.Height - top.Value - bottom.Value - cs.Margin.Vertical);
            }

            SceneSize size = Measure(child, box.Width, box.Height, width, height);
            double x = left is not null ? box.X + left.Value + cs.Margin.Left : right is not null ? box.X + box.Width - right.Value - size.Width - cs.Margin.Right : box.X + cs.Margin.Left;
            double y = top is not null ? box.Y + top.Value + cs.Margin.Top : bottom is not null ? box.Y + box.Height - bottom.Value - size.Height - cs.Margin.Bottom : box.Y + cs.Margin.Top;
            Arrange(child, new SceneRect(x, y, size.Width, size.Height));
        }
    }
}
