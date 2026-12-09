namespace Markwardt.ControlScript;

/// <summary>
/// The layout of menu bars, menus and context menus: titles in a bar, and the item rows of an open popup.
/// </summary>
internal sealed class MenuLayout : ILayoutAlgorithm
{
    /// <inheritdoc />
    public SceneSize MeasureContent(SceneNode node, double? contentWidth, double? contentHeight, ILayoutContext context)
    {
        switch (node.Kind)
        {
            case SceneWidgetKind.MenuBar:
                double titles = node.Children.Where(child => child.Visible && child.Kind == SceneWidgetKind.Menu).Sum(menu => context.Geometry.MenuTitleSize(menu).Width);
                return new SceneSize(contentWidth ?? titles, contentHeight ?? context.Geometry.MenuBarHeight(node));
            case SceneWidgetKind.Menu:
                return context.Geometry.MenuTitleSize(node);
            default:
                return context.Geometry.MeasurePopup(node).Size;
        }
    }

    /// <inheritdoc />
    public void Arrange(SceneNode node, SceneRect contentBox, ILayoutContext context)
    {
        switch (node.Kind)
        {
            case SceneWidgetKind.MenuBar:
                double x = contentBox.X;
                foreach (SceneNode menu in node.Children.Where(child => child.Visible && child.Kind == SceneWidgetKind.Menu))
                {
                    SceneSize size = context.Geometry.MenuTitleSize(menu);
                    context.Arrange(menu, new SceneRect(x, contentBox.Y, size.Width, contentBox.Height));
                    x += size.Width;
                }

                break;
            case SceneWidgetKind.Menu when node.Properties.Get("Open", false):
                bool topLevel = node.Parent?.Kind == SceneWidgetKind.MenuBar;
                ArrangePopup(node, topLevel ? 0 : node.Frame.Width, topLevel ? node.Frame.Height : 0, context);
                break;
            case SceneWidgetKind.ContextMenu:
                ArrangePopup(node, 0, 0, context);
                break;
        }
    }

    private void ArrangePopup(SceneNode menu, double originX, double originY, ILayoutContext context)
    {
        foreach (KeyValuePair<SceneNode, SceneRect> row in context.Geometry.MeasurePopup(menu).Rows)
        {
            context.Arrange(row.Key, row.Value.Offset(originX, originY));
        }
    }
}
