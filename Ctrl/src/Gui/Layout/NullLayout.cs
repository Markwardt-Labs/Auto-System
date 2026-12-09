namespace Markwardt.ControlScript;

/// <summary>
/// An algorithm for nodes whose content is placed by their parent (table rows, menu items).
/// </summary>
internal sealed class NullLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
        => new(contentWidth ?? 0, contentHeight ?? 0);

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
    }
}
