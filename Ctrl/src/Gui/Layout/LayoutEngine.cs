namespace Markwardt.ControlScript;

/// <summary>
/// Computes the frames of a styled scene tree with the documented flexbox subset, in logical pixels with a border-box model.
/// </summary>
internal interface ILayoutEngine
{
    /// <summary>
    /// Lays out a tree whose styles are already resolved, filling the given size with the root. Sets <see cref="SceneNode.Frame" />, <see cref="SceneNode.Bounds" />, <see cref="SceneNode.IsLaidOut" />, content sizes and scroll clamping on every node.
    /// </summary>
    /// <param name="root">The root, normally a window node.</param>
    /// <param name="width">The window width.</param>
    /// <param name="height">The window height.</param>
    void Layout(SceneNode root, double width, double height);

    /// <summary>
    /// Measures a styled node on its own.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="availableWidth">The width available to the node's parent content, or null for unlimited.</param>
    /// <param name="availableHeight">The height available to the node's parent content, or null for unlimited.</param>
    /// <returns>The border box size.</returns>
    SceneSize Measure(SceneNode node, double? availableWidth = null, double? availableHeight = null);
}

/// <inheritdoc />
internal sealed class LayoutEngine(ILayoutAlgorithmSelector algorithms, ITextLayouter text, IImageProvider images, IWidgetGeometry geometry, SceneMetrics metrics) : ILayoutEngine
{
    /// <inheritdoc />
    public void Layout(SceneNode root, double width, double height)
    {
        LayoutContext context = new(algorithms, text, images, geometry, metrics);
        context.Arrange(root, new SceneRect(0, 0, width, height));
        AssignBounds(root, 0, 0);
        foreach (SceneNode menu in root.Descendants().Where(node => node.Kind == SceneWidgetKind.ContextMenu && node.Visible && node.Parent is not null && node.Properties.Get("Open", false)))
        {
            SceneRect parent = menu.Parent!.Bounds;
            SceneSize size = geometry.MeasurePopup(menu).Size;
            double x = menu.Properties.Get("OpenX", 0.0) - parent.X;
            double y = menu.Properties.Get("OpenY", 0.0) - parent.Y;
            context.Arrange(menu, new SceneRect(x, y, size.Width, size.Height));
            AssignBounds(menu, parent.X, parent.Y);
        }

        root.MarkClean();
    }

    /// <inheritdoc />
    public SceneSize Measure(SceneNode node, double? availableWidth = null, double? availableHeight = null)
        => new LayoutContext(algorithms, text, images, geometry, metrics).Measure(node, availableWidth, availableHeight);

    private void AssignBounds(SceneNode node, double originX, double originY)
    {
        node.Bounds = node.Frame.Offset(originX, originY);
        foreach (SceneNode child in node.Children.Where(child => child.IsLaidOut))
        {
            AssignBounds(child, node.Bounds.X, node.Bounds.Y);
        }
    }
}
