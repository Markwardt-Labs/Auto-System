namespace Markwardt.ControlScript;

/// <summary>
/// Lays out the children of one kind of container and measures its content.
/// </summary>
internal interface ILayoutAlgorithm
{
    /// <summary>
    /// Measures the content box of a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="contentWidth">The definite content width, or null to size to content.</param>
    /// <param name="contentHeight">The definite content height, or null to size to content.</param>
    /// <param name="context">The layout services.</param>
    /// <returns>The content size; a definite dimension is returned as given.</returns>
    SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context);

    /// <summary>
    /// Places the children of a node whose own frame is already set.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="contentBox">The content box relative to the node's border box.</param>
    /// <param name="context">The layout services.</param>
    void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context);
}
