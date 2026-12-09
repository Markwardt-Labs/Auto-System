namespace Markwardt.ControlScript;

/// <summary>
/// The table of built-in widgets: kinds, primary arguments, properties with the types they expect, events and default events. It is the runtime's copy of the widget tables of the library documentation.
/// </summary>
internal interface IUiWidgetCatalog
{
    /// <summary>
    /// Gets the window pseudo widget, whose properties are the window properties and whose events are the window events.
    /// </summary>
    UiWidgetInfo Window { get; }

    /// <summary>
    /// Finds a widget by the name written in scripts.
    /// </summary>
    /// <param name="name">The widget name.</param>
    /// <returns>The widget, or <see langword="null" /> when the name is not a built-in widget.</returns>
    UiWidgetInfo? Find(string name);

    /// <summary>
    /// Gets the expected type of a style property, used to resolve enumeration shorthands in styles.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>The type, or <see langword="null" />.</returns>
    ScriptType? StyleType(string name);

    /// <summary>
    /// Determines whether a name is a style property (a property a <c>style</c> may set).
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True for style properties.</returns>
    bool IsStyleProperty(string name);
}

/// <inheritdoc />
internal sealed class UiWidgetCatalog : IUiWidgetCatalog
{
    /// <summary>
    /// Creates the catalog.
    /// </summary>
    public UiWidgetCatalog()
    {
        foreach (string name in new[] { "Align", "AlignSelf" })
        {
            styleTypes[name] = Enumeration("Alignment");
        }

        styleTypes["Justify"] = Enumeration("Justification");
        styleTypes["Position"] = Enumeration("PositionMode");
        styleTypes["Overflow"] = Enumeration("OverflowMode");
        styleTypes["Cursor"] = Enumeration("CursorShape");
        styleTypes["FontStyle"] = Enumeration("FontStyle");
        styleTypes["TextAlign"] = Enumeration("TextAlignment");
        styleTypes["TextDecoration"] = Enumeration("TextDecoration");
        styleTypes["FontWeight"] = Enumeration("FontWeight");
        foreach (string name in new[]
        {
            "Width", "Height", "MinimumWidth", "MaximumWidth", "MinimumHeight", "MaximumHeight", "AspectRatio", "Grow", "Shrink", "Basis", "Wrap", "Gap", "RowGap", "ColumnGap",
            "Padding", "Margin", "PaddingHorizontal", "PaddingVertical", "PaddingTop", "PaddingRight", "PaddingBottom", "PaddingLeft", "MarginHorizontal", "MarginVertical", "MarginTop", "MarginRight", "MarginBottom", "MarginLeft",
            "Top", "Right", "Bottom", "Left", "StackOrder", "Background", "Color", "Opacity", "CornerRadius", "BorderWidth", "BorderColor", "Shadow", "Font", "FontSize", "LineHeight", "LetterSpacing", "Transition",
        })
        {
            styleTypes.TryAdd(name, null);
        }

        List<UiWidgetPropertyInfo> common =
        [
            Property("Name", UiWidgetPropertyTarget.Name),
            Property("Visible", UiWidgetPropertyTarget.Visible),
            Property("Enabled", UiWidgetPropertyTarget.Enabled),
            Property("Selected", UiWidgetPropertyTarget.Selected),
            Property("Tooltip", UiWidgetPropertyTarget.Tooltip),
            Property("Style", UiWidgetPropertyTarget.Style),
            Property("Focusable", UiWidgetPropertyTarget.Focusable),
            Property("TabIndex", UiWidgetPropertyTarget.TabIndex),
            Property("WindowDrag", UiWidgetPropertyTarget.WindowDrag),
            Property("ColumnSpan"),
            Property("RowSpan"),
            .. styleTypes.Select(entry => Property(entry.Key, UiWidgetPropertyTarget.Scene, entry.Value)),
        ];
        List<UiWidgetEventInfo> events =
        [
            Pointer("Click"), Pointer("DoubleClick"), Pointer("RightClick"), Pointer("Press"), Pointer("Release"),
            Pointer("PointerEnter", false), Pointer("PointerLeave", false), Pointer("PointerMove"),
            Event("Wheel", true, "X", "Y", "DeltaX", "DeltaY", "Modifiers"),
            Event("KeyDown", true, "Key", "Text", "Modifiers", "Repeat"), Event("KeyUp", true, "Key", "Text", "Modifiers", "Repeat"),
            Event("GotFocus", false), Event("LostFocus", false),
        ];

        Add("Row", SceneWidgetKind.Row, common, events);
        Add("Column", SceneWidgetKind.Column, common, events);
        Add("Stack", SceneWidgetKind.Stack, common, events);
        Add("Grid", SceneWidgetKind.Grid, common, events, null, null, Property("Columns"));
        Add("ScrollView", SceneWidgetKind.ScrollView, common, events, null, "Scroll", Property("Axis", UiWidgetPropertyTarget.Scene, Enumeration("ScrollAxis")), Property("ScrollbarVisibility", UiWidgetPropertyTarget.Scene, Enumeration("ScrollbarVisibility")), Property("ScrollX", UiWidgetPropertyTarget.ScrollX), Property("ScrollY", UiWidgetPropertyTarget.ScrollY), Event("Scroll", false, "X", "Y"));
        Add("Splitter", SceneWidgetKind.Splitter, common, events, null, null, Property("Orientation", UiWidgetPropertyTarget.Scene, Enumeration("Orientation")), Property("Ratio", UiWidgetPropertyTarget.Scene, null, true));
        Add("TabView", SceneWidgetKind.TabView, common, events, null, "Change", Property("SelectedIndex", UiWidgetPropertyTarget.Scene, null, true), Event("Change", false, "Index"));
        Add("Tab", SceneWidgetKind.Tab, common, events, "Title", null, Property("Title", UiWidgetPropertyTarget.Text));
        Add("TitleBar", SceneWidgetKind.TitleBar, common, events, null, null, Property("Title"), Property("Buttons", UiWidgetPropertyTarget.Scene, ScriptType.ListOf(Enumeration("WindowButton"))));
        Add("Spacer", SceneWidgetKind.Spacer, common, events);
        Add("Divider", SceneWidgetKind.Divider, common, events, null, null, Property("Orientation", UiWidgetPropertyTarget.Scene, Enumeration("Orientation")));
        Add("Text", SceneWidgetKind.Text, common, events, "Text", "Click", Property("Text", UiWidgetPropertyTarget.Text), Property("Selectable"), Property("MaximumLines"), Property("Ellipsis"), Property("WrapText"));
        Add("Button", SceneWidgetKind.Button, common, events, "Label", "Click", Property("Label", UiWidgetPropertyTarget.Text), Property("Variant", UiWidgetPropertyTarget.Scene, Enumeration("ButtonVariant")));
        List<UiWidgetPropertyInfo> inputProperties =
        [
            Property("Placeholder"),
            Property("Value", UiWidgetPropertyTarget.Scene, null, true),
            Property("Kind", UiWidgetPropertyTarget.Scene, Enumeration("InputKind")),
            Property("Secret"),
            Property("ReadOnly"),
            Property("MaximumLength"),
            Property("Minimum"),
            Property("Maximum"),
        ];
        Add("Input", SceneWidgetKind.Input, common, events, "Placeholder", "Submit", [.. inputProperties, Event("Change", false, "Value"), Event("Submit", false, "Value")]);
        Add("TextArea", SceneWidgetKind.TextArea, common, events, "Placeholder", "Change", [.. inputProperties, Property("Rows"), Event("Change", false, "Value")]);
        Add("CheckBox", SceneWidgetKind.CheckBox, common, events, "Label", "Change", Property("Label", UiWidgetPropertyTarget.Text), Property("Checked", UiWidgetPropertyTarget.Scene, null, true), Event("Change", false, "Checked"));
        Add("Switch", SceneWidgetKind.Switch, common, events, "Label", "Change", Property("Label", UiWidgetPropertyTarget.Text), Property("Checked", UiWidgetPropertyTarget.Scene, null, true), Event("Change", false, "Checked"));
        Add("Slider", SceneWidgetKind.Slider, common, events, null, "Change", Property("Value", UiWidgetPropertyTarget.Scene, null, true), Property("Minimum"), Property("Maximum"), Property("Step"), Event("Change", false, "Value"));
        Add("Dropdown", SceneWidgetKind.Dropdown, common, events, "Placeholder", "Change", Property("Placeholder"), Property("Items", UiWidgetPropertyTarget.Script), Property("Value", UiWidgetPropertyTarget.Script, null, true), Event("Change", false, "Value"));
        Add("DatePicker", SceneWidgetKind.DatePicker, common, events, null, "Change", Property("Value", UiWidgetPropertyTarget.Script, null, true), Property("Minimum"), Property("Maximum"), Property("Clearable"), Event("Change", false, "Value"));
        Add("Progress", SceneWidgetKind.Progress, common, events, "Value", null, Property("Value"), Property("Minimum"), Property("Maximum"), Property("Variant", UiWidgetPropertyTarget.Scene, Enumeration("ProgressVariant")));
        Add("Image", SceneWidgetKind.Image, common, events, "Source", "Click", Property("Source"), Property("Fit", UiWidgetPropertyTarget.Scene, Enumeration("ImageFit")));
        Add("ListView", SceneWidgetKind.ListView, common, events, null, "Select", Property("Items", UiWidgetPropertyTarget.Script), Property("ItemHeight"), Property("SelectedIndex", UiWidgetPropertyTarget.Script, null, true), Property("ItemKey", UiWidgetPropertyTarget.Script), Event("Select", false, "Index"));
        Add("TableView", SceneWidgetKind.TableView, common, events, null, "Select", Property("Items", UiWidgetPropertyTarget.Script), Property("RowHeight"), Property("SelectedIndex", UiWidgetPropertyTarget.Script, null, true), Property("Sortable"), Property("Striped"), Property("SortColumn", UiWidgetPropertyTarget.Script, null, true), Property("SortDirection", UiWidgetPropertyTarget.Script, Enumeration("SortDirection"), true), Event("Select", false, "Index"), Event("SortChange", false, "ColumnIndex", "Direction"));
        Add("TableColumn", SceneWidgetKind.TableColumn, common, events, "Header", null, Property("Header", UiWidgetPropertyTarget.Text), Property("Value", UiWidgetPropertyTarget.Script), Property("SortKey", UiWidgetPropertyTarget.Script));
        Add("Canvas", SceneWidgetKind.Canvas, common, events, null, null, Event("Draw", false, "Canvas"), Event("TextInput", false, "Text"), Event("Composition", false, "Text"));
        Add("MenuBar", SceneWidgetKind.MenuBar, common, events);
        Add("Menu", SceneWidgetKind.Menu, common, events, "Title", null, Property("Title", UiWidgetPropertyTarget.Text));
        Add("MenuItem", SceneWidgetKind.MenuItem, common, events, "Label", "Click", Property("Label", UiWidgetPropertyTarget.Text), Property("Checked"), Property("Icon"));
        Add("Separator", SceneWidgetKind.Separator, common, events);
        Add("ContextMenu", SceneWidgetKind.ContextMenu, common, events);

        Window = new UiWidgetInfo
        {
            Name = "Window",
            Kind = SceneWidgetKind.Window,
            Properties = new Dictionary<string, UiWidgetPropertyInfo>
            {
                ["Title"] = Property("Title"),
                ["Width"] = Property("Width", UiWidgetPropertyTarget.Script),
                ["Height"] = Property("Height", UiWidgetPropertyTarget.Script),
                ["MinimumWidth"] = Property("MinimumWidth", UiWidgetPropertyTarget.Script),
                ["MinimumHeight"] = Property("MinimumHeight", UiWidgetPropertyTarget.Script),
                ["MaximumWidth"] = Property("MaximumWidth", UiWidgetPropertyTarget.Script),
                ["MaximumHeight"] = Property("MaximumHeight", UiWidgetPropertyTarget.Script),
                ["Resizable"] = Property("Resizable"),
                ["Decorated"] = Property("Decorated"),
                ["FullScreen"] = Property("FullScreen", UiWidgetPropertyTarget.Script),
                ["AlwaysOnTop"] = Property("AlwaysOnTop", UiWidgetPropertyTarget.Script),
                ["Transparent"] = Property("Transparent"),
                ["Kind"] = Property("Kind", UiWidgetPropertyTarget.Script, Enumeration("WindowKind")),
                ["Parent"] = Property("Parent", UiWidgetPropertyTarget.Script),
                ["Icon"] = Property("Icon", UiWidgetPropertyTarget.Script),
                ["Background"] = Property("Background"),
                ["Style"] = Property("Style", UiWidgetPropertyTarget.Style),
                ["Opacity"] = Property("Opacity"),
                ["CornerRadius"] = Property("CornerRadius"),
                ["Shadow"] = Property("Shadow"),
                ["BorderWidth"] = Property("BorderWidth"),
                ["BorderColor"] = Property("BorderColor"),
                ["Padding"] = Property("Padding"),
                ["ResizeBorder"] = Property("ResizeBorder"),
                ["RememberGeometry"] = Property("RememberGeometry", UiWidgetPropertyTarget.Script),
                ["Color"] = Property("Color"),
                ["Font"] = Property("Font"),
                ["FontSize"] = Property("FontSize"),
                ["FontWeight"] = Property("FontWeight", UiWidgetPropertyTarget.Scene, Enumeration("FontWeight")),
            },
            Events = new Dictionary<string, UiWidgetEventInfo>
            {
                ["Open"] = Event("Open", false),
                ["Close"] = Event("Close", false),
                ["Resize"] = Event("Resize", false, "Width", "Height"),
                ["GotFocus"] = Event("GotFocus", false),
                ["LostFocus"] = Event("LostFocus", false),
                ["KeyDown"] = Event("KeyDown", true, "Key", "Text", "Modifiers", "Repeat"),
                ["Drop"] = Event("Drop", false, "Paths"),
            },
        };
    }

    private readonly Dictionary<string, UiWidgetInfo> widgets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ScriptType?> styleTypes = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public UiWidgetInfo Window { get; }

    /// <inheritdoc />
    public UiWidgetInfo? Find(string name)
        => widgets.GetValueOrDefault(name);

    /// <inheritdoc />
    public ScriptType? StyleType(string name)
        => styleTypes.GetValueOrDefault(name);

    /// <inheritdoc />
    public bool IsStyleProperty(string name)
        => styleTypes.ContainsKey(name);

    private ScriptType Enumeration(string name)
        => ScriptType.ForEnumeration(name == "WindowButton" ? UiTypes.WindowButton : BuiltinEnumerations.Find(name) ?? throw new InvalidOperationException($"The enumeration {name} is not defined"));

    private UiWidgetPropertyInfo Property(string name, UiWidgetPropertyTarget target = UiWidgetPropertyTarget.Scene, ScriptType? expected = null, bool twoWay = false)
        => new() { Name = name, Target = target, Expected = expected, TwoWay = twoWay };

    private UiWidgetEventInfo Event(string name, bool bubbles, params string[] fields)
        => new() { Name = name, Fields = fields, Bubbles = bubbles };

    private UiWidgetEventInfo Pointer(string name, bool bubbles = true)
        => Event(name, bubbles, "X", "Y", "WindowX", "WindowY", "Button", "ClickCount", "Modifiers");

    private void Add(string name, SceneWidgetKind kind, List<UiWidgetPropertyInfo> common, List<UiWidgetEventInfo> commonEvents, string? primary = null, string? defaultEvent = null, params object[] extras)
    {
        Dictionary<string, UiWidgetPropertyInfo> properties = common.ToDictionary(property => property.Name, StringComparer.Ordinal);
        Dictionary<string, UiWidgetEventInfo> events = commonEvents.ToDictionary(item => item.Name, StringComparer.Ordinal);
        foreach (object extra in extras.SelectMany(item => item is IEnumerable<object> many ? many : [item]))
        {
            switch (extra)
            {
                case UiWidgetPropertyInfo property:
                    properties[property.Name] = property;
                    break;
                case UiWidgetEventInfo item:
                    events[item.Name] = item;
                    break;
            }
        }

        widgets[name] = new UiWidgetInfo { Name = name, Kind = kind, Primary = primary, DefaultEvent = defaultEvent, Properties = properties, Events = events };
    }
}
