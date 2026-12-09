namespace Markwardt.ControlScript;

/// <summary>
/// Knows which parts each widget is made of (the table in the library's style parts section) and which widget names can be used with <c>for</c>.
/// </summary>
internal interface IStylePartCatalog
{
    /// <summary>
    /// Lists the parts of a widget kind.
    /// </summary>
    /// <param name="kind">The widget kind.</param>
    /// <returns>The part names in documentation order, empty for a widget without parts.</returns>
    IReadOnlyList<string> PartsOf(SceneWidgetKind kind);

    /// <summary>
    /// Determines whether a name is a part of a widget kind.
    /// </summary>
    /// <param name="kind">The widget kind.</param>
    /// <param name="part">The part name.</param>
    /// <returns>True when the widget has the part.</returns>
    bool IsPart(SceneWidgetKind kind, string part);

    /// <summary>
    /// Finds the widget kind a widget name stands for.
    /// </summary>
    /// <param name="widgetName">The widget name as written in a script (<c>Button</c>), case sensitive.</param>
    /// <param name="kind">The widget kind.</param>
    /// <returns>True when the name is a built-in widget a style can target.</returns>
    bool TryGetKind(string widgetName, out SceneWidgetKind kind);
}

/// <inheritdoc />
internal sealed class StylePartCatalog : IStylePartCatalog
{
    private readonly Dictionary<SceneWidgetKind, string[]> parts = new()
    {
        [SceneWidgetKind.Button] = ["Label"],
        [SceneWidgetKind.CheckBox] = ["Box", "Mark", "Label"],
        [SceneWidgetKind.Switch] = ["Track", "Thumb", "Label"],
        [SceneWidgetKind.Slider] = ["Track", "Fill", "Thumb"],
        [SceneWidgetKind.Progress] = ["Track", "Fill"],
        [SceneWidgetKind.Input] = ["Placeholder", "Caret", "Selection"],
        [SceneWidgetKind.TextArea] = ["Placeholder", "Caret", "Selection"],
        [SceneWidgetKind.Dropdown] = ["Arrow", "Popup", "Item"],
        [SceneWidgetKind.DatePicker] = ["Popup", "Day"],
        [SceneWidgetKind.TabView] = ["Header", "Tab", "Panel"],
        [SceneWidgetKind.TableView] = ["Header", "Row", "Cell"],
        [SceneWidgetKind.ListView] = ["Row"],
        [SceneWidgetKind.ScrollView] = ["Track", "Thumb"],
        [SceneWidgetKind.Splitter] = ["Handle"],
        [SceneWidgetKind.MenuBar] = ["Item", "Popup", "Separator"],
        [SceneWidgetKind.Menu] = ["Item", "Popup", "Separator"],
        [SceneWidgetKind.ContextMenu] = ["Item", "Popup", "Separator"],
        [SceneWidgetKind.TitleBar] = ["Title", "Button"],
        [SceneWidgetKind.Window] = ["Client"],
    };

    private readonly HashSet<SceneWidgetKind> internalKinds = [SceneWidgetKind.ListItem, SceneWidgetKind.TableRow, SceneWidgetKind.TableCell];

    /// <inheritdoc />
    public IReadOnlyList<string> PartsOf(SceneWidgetKind kind)
        => parts.TryGetValue(kind, out string[]? names) ? names : [];

    /// <inheritdoc />
    public bool IsPart(SceneWidgetKind kind, string part)
        => PartsOf(kind).Contains(part);

    /// <inheritdoc />
    public bool TryGetKind(string widgetName, out SceneWidgetKind kind)
        => Enum.TryParse(widgetName, false, out kind) && Enum.IsDefined(kind) && !internalKinds.Contains(kind);
}
