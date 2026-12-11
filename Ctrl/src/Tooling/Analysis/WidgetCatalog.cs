namespace Markwardt.ControlScript;

/// <summary>
/// The built-in widgets with their properties and events, which the registry does not describe.
/// </summary>
internal interface IWidgetCatalog
{
    /// <summary>
    /// Gets the names of all widgets.
    /// </summary>
    IReadOnlyList<string> Names { get; }

    /// <summary>
    /// Gets the properties of a window entity.
    /// </summary>
    IReadOnlyDictionary<string, string> WindowProperties { get; }

    /// <summary>
    /// Gets the events of a window entity.
    /// </summary>
    IReadOnlyList<string> WindowEvents { get; }

    /// <summary>
    /// Gets the properties of the application entity.
    /// </summary>
    IReadOnlyDictionary<string, string> ApplicationProperties { get; }

    /// <summary>
    /// Gets the properties of a tray entity.
    /// </summary>
    IReadOnlyDictionary<string, string> TrayProperties { get; }

    /// <summary>
    /// Gets the events of a tray entity.
    /// </summary>
    IReadOnlyList<string> TrayEvents { get; }

    /// <summary>
    /// Gets the names of the instance-level handlers.
    /// </summary>
    IReadOnlyList<string> InstanceEvents { get; }

    /// <summary>
    /// Gets the style property names.
    /// </summary>
    IReadOnlyDictionary<string, string> StyleProperties { get; }

    /// <summary>
    /// Finds a widget.
    /// </summary>
    /// <param name="name">The widget name.</param>
    /// <returns>The widget, or null when no widget has the name.</returns>
    WidgetInfo? Find(string name);

    /// <summary>
    /// Gets the expected type of a property of a widget, searching the widget, the common node properties and the style properties.
    /// </summary>
    /// <param name="widget">The widget, or null for a component or an entity such as a style.</param>
    /// <param name="property">The property name.</param>
    /// <returns>The type name, or null when the property does not exist.</returns>
    string? PropertyType(WidgetInfo? widget, string property);

    /// <summary>
    /// Gets every property name that is valid on a widget.
    /// </summary>
    /// <param name="widget">The widget, or null for the properties every node has.</param>
    /// <returns>The names.</returns>
    IReadOnlyList<string> PropertyNames(WidgetInfo? widget);

    /// <summary>
    /// Gets every event name that is valid on a widget.
    /// </summary>
    /// <param name="widget">The widget, or null for the events every node has.</param>
    /// <returns>The names.</returns>
    IReadOnlyList<string> EventNames(WidgetInfo? widget);
}

/// <inheritdoc />
internal sealed class WidgetCatalog : IWidgetCatalog
{
    /// <summary>
    /// Creates the catalog with the widgets of the library documentation.
    /// </summary>
    public WidgetCatalog()
    {
        StyleProperties = Parse(
            "Width:Length Height:Length MinimumWidth:Length MaximumWidth:Length MinimumHeight:Length MaximumHeight:Length AspectRatio:Number "
            + "Grow:Number Shrink:Number Basis:Length Align:Alignment AlignSelf:Alignment Justify:Justification Wrap:Condition Gap:Number RowGap:Number ColumnGap:Number "
            + "Padding:Any Margin:Any PaddingHorizontal:Number PaddingVertical:Number PaddingTop:Number PaddingRight:Number PaddingBottom:Number PaddingLeft:Number "
            + "MarginHorizontal:Number MarginVertical:Number MarginTop:Number MarginRight:Number MarginBottom:Number MarginLeft:Number "
            + "Position:PositionMode Top:Length Right:Length Bottom:Length Left:Length StackOrder:Integer Overflow:OverflowMode "
            + "Background:Any Color:Any Opacity:Number CornerRadius:Any BorderWidth:Number BorderColor:Any Shadow:Any Cursor:CursorShape "
            + "Font:Any FontSize:Number FontWeight:FontWeight FontStyle:FontStyle LineHeight:Number TextAlign:TextAlignment LetterSpacing:Number TextDecoration:TextDecoration "
            + "Transition:Any");
        CommonProperties = Parse("Name:Any Visible:Condition Enabled:Condition Selected:Condition Tooltip:Text Style:Any Focusable:Condition TabIndex:Integer WindowDrag:Condition ColumnSpan:Integer RowSpan:Integer");
        CommonEvents = ["Click", "DoubleClick", "RightClick", "Press", "Release", "PointerEnter", "PointerLeave", "PointerMove", "Wheel", "KeyDown", "KeyUp", "GotFocus", "LostFocus"];
        WindowProperties = Parse(
            "Title:Text Width:Number Height:Number MinimumWidth:Number MinimumHeight:Number MaximumWidth:Number MaximumHeight:Number Resizable:Condition Decorated:Condition FullScreen:Condition "
            + "AlwaysOnTop:Condition Transparent:Condition Kind:WindowKind Parent:Any Icon:Text Background:Any Style:Any Opacity:Number CornerRadius:Any Shadow:Any BorderWidth:Number "
            + "BorderColor:Any Padding:Any ResizeBorder:Number RememberGeometry:Condition "
            + "Color:Any Font:Any FontSize:Number FontWeight:FontWeight FontStyle:FontStyle LineHeight:Number TextAlign:TextAlignment LetterSpacing:Number TextDecoration:TextDecoration");
        WindowEvents = ["Open", "Close", "Resize", "GotFocus", "LostFocus", "KeyDown", "KeyUp", "Drop"];
        ApplicationProperties = Parse("Name:Text Description:Text Singleton:Condition KeepAlive:Condition Permissions:List StorePaths:List Paths:List Callable:Condition SharedStorage:Condition MaximumMemory:Integer");
        TrayProperties = Parse("Icon:Text Tooltip:Text Visible:Condition");
        TrayEvents = ["Click", "RightClick", "Scroll"];
        InstanceEvents = ["Prepare", "Start", "Stop", "Message", "Reload", "Error"];

        Define("Row");
        Define("Column");
        Define("Stack");
        Define("Grid", null, "Columns:Any");
        Define("ScrollView", null, "Axis:ScrollAxis ScrollbarVisibility:ScrollbarVisibility ScrollX:Number ScrollY:Number", "Scroll", "Scroll");
        Define("Splitter", null, "Orientation:Orientation Ratio:Number");
        Define("TabView", null, "SelectedIndex:Integer", "Change", "Change");
        Define("Tab", "Title", "Title:Text Enabled:Condition");
        Define("TitleBar", null, "Title:Text Buttons:List");
        Define("Spacer");
        Define("Divider", null, "Orientation:Orientation");
        Define("Text", "Text", "Text:Any Selectable:Condition MaximumLines:Integer Ellipsis:Condition WrapText:Condition", "", "Click");
        Define("Button", "Label", "Label:Text Variant:ButtonVariant", "Click", "Click");
        Define("Input", "Placeholder", "Placeholder:Text Value:Any Kind:InputKind Secret:Condition ReadOnly:Condition MaximumLength:Integer Minimum:Number Maximum:Number", "Change Submit", "Submit");
        Define("TextArea", "Placeholder", "Placeholder:Text Value:Any Kind:InputKind Secret:Condition ReadOnly:Condition MaximumLength:Integer Minimum:Number Maximum:Number Rows:Integer", "Change", "Change");
        Define("CheckBox", "Label", "Label:Text Checked:Condition", "Change", "Change");
        Define("Switch", "Label", "Label:Text Checked:Condition", "Change", "Change");
        Define("Slider", null, "Value:Number Minimum:Number Maximum:Number Step:Number", "Change", "Change");
        Define("Dropdown", "Placeholder", "Placeholder:Text Items:Any Value:Any", "Change", "Change");
        Define("DatePicker", null, "Value:Any Minimum:Any Maximum:Any Clearable:Condition", "Change", "Change");
        Define("Progress", "Value", "Value:Any Minimum:Number Maximum:Number Variant:ProgressVariant");
        Define("Image", "Source", "Source:Text Fit:ImageFit", "", "Click");
        Define("ListView", null, "Items:Any ItemHeight:Number SelectedIndex:Any ItemKey:Any", "Select", "Select");
        Define("TableView", null, "Items:Any RowHeight:Number SelectedIndex:Any Sortable:Condition Striped:Condition SortColumn:Any SortDirection:Any", "Select SortChange", "Select");
        Define("TableColumn", "Header", "Header:Text Value:Any SortKey:Any Width:Length TextAlign:TextAlignment");
        Define("Canvas", null, string.Empty, "Draw TextInput Composition");
        Define("MenuBar");
        Define("Menu", "Title", "Title:Text");
        Define("MenuItem", "Label", "Label:Text Checked:Condition Enabled:Condition Icon:Text", "Click", "Click");
        Define("Separator");
        Define("ContextMenu");
    }

    private readonly Dictionary<string, WidgetInfo> widgets = [];

    /// <inheritdoc />
    public IReadOnlyList<string> Names => [.. widgets.Keys];

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> WindowProperties { get; }

    /// <inheritdoc />
    public IReadOnlyList<string> WindowEvents { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> ApplicationProperties { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> TrayProperties { get; }

    /// <inheritdoc />
    public IReadOnlyList<string> TrayEvents { get; }

    /// <inheritdoc />
    public IReadOnlyList<string> InstanceEvents { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> StyleProperties { get; }

    private IReadOnlyDictionary<string, string> CommonProperties { get; }

    private IReadOnlyList<string> CommonEvents { get; }

    /// <inheritdoc />
    public WidgetInfo? Find(string name)
        => widgets.GetValueOrDefault(name);

    /// <inheritdoc />
    public string? PropertyType(WidgetInfo? widget, string property)
    {
        if (widget is not null && widget.Properties.TryGetValue(property, out string? own))
        {
            return own;
        }

        return CommonProperties.TryGetValue(property, out string? common) ? common : StyleProperties.GetValueOrDefault(property);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> PropertyNames(WidgetInfo? widget)
        => [.. (widget?.Properties.Keys ?? []).Concat(CommonProperties.Keys).Concat(StyleProperties.Keys).Distinct()];

    /// <inheritdoc />
    public IReadOnlyList<string> EventNames(WidgetInfo? widget)
        => [.. CommonEvents.Concat(widget?.Events ?? []).Distinct()];

    private IReadOnlyDictionary<string, string> Parse(string text)
        => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(entry => entry.Split(':')).ToDictionary(parts => parts[0], parts => parts[1]);

    private void Define(string name, string? primary = null, string properties = "", string events = "", string? defaultEvent = null)
        => widgets[name] = new()
        {
            Name = name,
            Primary = primary,
            Properties = Parse(properties),
            Events = events.Split(' ', StringSplitOptions.RemoveEmptyEntries),
            DefaultEvent = defaultEvent,
        };
}
