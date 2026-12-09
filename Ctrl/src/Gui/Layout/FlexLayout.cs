namespace Markwardt.ControlScript;

/// <summary>
/// The layout of a row or column container, delegating to the flex engine.
/// </summary>
/// <param name="direction">The flex direction.</param>
/// <param name="engine">The flex layout engine.</param>
internal sealed class FlexLayout(SceneFlexDirection direction, IFlexEngine engine) : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
        => engine.Measure(node, direction, contentWidth, contentHeight, false, context);

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
        => engine.Arrange(node, direction, contentBox, false, context);
}
