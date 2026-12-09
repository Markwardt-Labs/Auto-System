namespace Markwardt.ControlScript;

/// <summary>
/// Chooses the layout algorithm of a node from its widget kind.
/// </summary>
internal interface ILayoutAlgorithmSelector
{
    /// <summary>
    /// Selects the algorithm for a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The algorithm.</returns>
    ILayoutAlgorithm Select(SceneNode node);
}

/// <inheritdoc />
internal sealed class LayoutAlgorithmSelector(IFlexEngine flex) : ILayoutAlgorithmSelector
{
    private readonly FlexLayout row = new(SceneFlexDirection.Row, flex);

    private readonly FlexLayout column = new(SceneFlexDirection.Column, flex);

    private readonly WindowLayout window = new(flex);

    private readonly StackLayout stack = new();

    private readonly GridLayout grid = new();

    private readonly ScrollLayout scroll = new(flex);

    private readonly SplitterLayout splitter = new();

    private readonly TabViewLayout tabs = new();

    private readonly ListLayout list = new();

    private readonly TableLayout table = new();

    private readonly MenuLayout menu = new();

    private readonly LeafLayout leaf = new();

    private readonly NullLayout none = new();

    /// <inheritdoc />
    public ILayoutAlgorithm Select(SceneNode node)
        => node.Kind switch
        {
            SceneWidgetKind.Window => window,
            SceneWidgetKind.Row or SceneWidgetKind.ListItem or SceneWidgetKind.TableCell => row,
            SceneWidgetKind.Column or SceneWidgetKind.Tab => column,
            SceneWidgetKind.Button when node.Children.Count > 0 => row,
            SceneWidgetKind.Stack => stack,
            SceneWidgetKind.Grid => grid,
            SceneWidgetKind.ScrollView => scroll,
            SceneWidgetKind.Splitter => splitter,
            SceneWidgetKind.TabView => tabs,
            SceneWidgetKind.ListView => list,
            SceneWidgetKind.TableView => table,
            SceneWidgetKind.MenuBar or SceneWidgetKind.Menu or SceneWidgetKind.ContextMenu => menu,
            SceneWidgetKind.TableRow or SceneWidgetKind.TableColumn or SceneWidgetKind.MenuItem or SceneWidgetKind.Separator => none,
            _ => leaf,
        };
}
