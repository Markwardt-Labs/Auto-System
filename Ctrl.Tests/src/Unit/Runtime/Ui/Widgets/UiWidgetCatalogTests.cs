namespace Markwardt.ControlScript.Tests;

public sealed class UiWidgetCatalogTests
{
    public static TheoryData<string, string?> PrimaryArguments()
        => new()
        {
            { "Row", null }, { "Column", null }, { "Stack", null }, { "Grid", null }, { "ScrollView", null }, { "Splitter", null }, { "TabView", null }, { "TitleBar", null }, { "Spacer", null }, { "Divider", null },
            { "Text", "Text" }, { "Button", "Label" }, { "Input", "Placeholder" }, { "TextArea", "Placeholder" }, { "CheckBox", "Label" }, { "Switch", "Label" }, { "Slider", null },
            { "Dropdown", "Placeholder" }, { "DatePicker", null }, { "Progress", "Value" }, { "Image", "Source" }, { "ListView", null }, { "TableView", null }, { "Canvas", null },
            { "Tab", "Title" }, { "TableColumn", "Header" }, { "Menu", "Title" }, { "MenuItem", "Label" }, { "MenuBar", null }, { "Separator", null }, { "ContextMenu", null },
        };

    public static TheoryData<string, string?> DefaultEvents()
        => new()
        {
            { "Button", "Click" }, { "MenuItem", "Click" }, { "Text", "Click" }, { "Image", "Click" },
            { "Input", "Submit" },
            { "TextArea", "Change" }, { "CheckBox", "Change" }, { "Switch", "Change" }, { "Slider", "Change" }, { "Dropdown", "Change" }, { "DatePicker", "Change" }, { "TabView", "Change" },
            { "ListView", "Select" }, { "TableView", "Select" },
            { "ScrollView", "Scroll" },
            { "Row", null }, { "Column", null }, { "Canvas", null }, { "Progress", null },
        };

    private readonly UiWidgetCatalog catalog = new();

    [Theory]
    [MemberData(nameof(PrimaryArguments))]
    public void EveryWidgetHasItsDocumentedPrimaryArgument(string widget, string? primary)
    {
        UiWidgetInfo info = catalog.Find(widget)!;

        Assert.NotNull(info);
        Assert.Equal(primary, info.Primary);
    }

    [Theory]
    [MemberData(nameof(DefaultEvents))]
    public void EveryWidgetHasItsDocumentedDefaultEvent(string widget, string? expected)
        => Assert.Equal(expected, catalog.Find(widget)!.DefaultEvent);

    [Theory]
    [InlineData("Row")]
    [InlineData("Button")]
    [InlineData("Input")]
    [InlineData("Canvas")]
    public void EveryWidgetAcceptsTheCommonProperties(string widget)
    {
        UiWidgetInfo info = catalog.Find(widget)!;

        foreach (string name in new[] { "Name", "Visible", "Enabled", "Selected", "Tooltip", "Style", "Focusable", "TabIndex", "WindowDrag", "Width", "Height", "Padding", "Background", "Grow" })
        {
            Assert.NotNull(info.Property(name));
        }
    }

    [Theory]
    [InlineData("Row")]
    [InlineData("Text")]
    [InlineData("Slider")]
    public void EveryWidgetEmitsTheCommonEvents(string widget)
    {
        UiWidgetInfo info = catalog.Find(widget)!;

        foreach (string name in new[] { "Click", "DoubleClick", "RightClick", "Press", "Release", "PointerEnter", "PointerLeave", "PointerMove", "Wheel", "KeyDown", "KeyUp", "GotFocus", "LostFocus" })
        {
            Assert.True(info.Events.ContainsKey(name), name);
        }
    }

    [Theory]
    [InlineData("Input", "Value")]
    [InlineData("TextArea", "Value")]
    [InlineData("CheckBox", "Checked")]
    [InlineData("Switch", "Checked")]
    [InlineData("Slider", "Value")]
    [InlineData("Dropdown", "Value")]
    [InlineData("DatePicker", "Value")]
    [InlineData("ListView", "SelectedIndex")]
    [InlineData("TableView", "SelectedIndex")]
    [InlineData("TabView", "SelectedIndex")]
    [InlineData("Splitter", "Ratio")]
    public void EditablePropertiesAreTwoWay(string widget, string property)
        => Assert.True(catalog.Find(widget)!.Property(property)!.TwoWay);

    [Theory]
    [InlineData("Text", "Text")]
    [InlineData("Button", "Label")]
    [InlineData("Progress", "Value")]
    [InlineData("Row", "Gap")]
    public void ReadOnlyPropertiesAreNotTwoWay(string widget, string property)
        => Assert.False(catalog.Find(widget)!.Property(property)?.TwoWay ?? false);

    [Fact]
    public void UnknownWidgetsAreNotFound()
        => Assert.Null(catalog.Find("Wibble"));

    [Fact]
    public void WidgetNamesAreCaseSensitive()
        => Assert.Null(catalog.Find("button"));

    [Fact]
    public void ChangeEventsCarryTheirDocumentedFields()
    {
        Assert.Equal(["Value"], catalog.Find("Input")!.Events["Change"].Fields);
        Assert.Equal(["Checked"], catalog.Find("CheckBox")!.Events["Change"].Fields);
        Assert.Equal(["Index"], catalog.Find("ListView")!.Events["Select"].Fields);
        Assert.Equal(["ColumnIndex", "Direction"], catalog.Find("TableView")!.Events["SortChange"].Fields);
        Assert.Equal(["X", "Y"], catalog.Find("ScrollView")!.Events["Scroll"].Fields);
    }

    [Fact]
    public void PointerEventsBubbleButEnterAndLeaveDoNot()
    {
        UiWidgetInfo button = catalog.Find("Button")!;

        Assert.True(button.Events["Click"].Bubbles);
        Assert.True(button.Events["KeyDown"].Bubbles);
        Assert.False(button.Events["PointerEnter"].Bubbles);
        Assert.False(button.Events["PointerLeave"].Bubbles);
        Assert.False(button.Events["GotFocus"].Bubbles);
    }

    [Fact]
    public void PointerEventsCarryThePointerPayload()
        => Assert.Equal(["X", "Y", "WindowX", "WindowY", "Button", "ClickCount", "Modifiers"], catalog.Find("Button")!.Events["Click"].Fields);

    [Fact]
    public void KeyEventsCarryTheKeyPayload()
        => Assert.Equal(["Key", "Text", "Modifiers", "Repeat"], catalog.Find("Input")!.Events["KeyDown"].Fields);

    [Fact]
    public void TheWindowHasItsOwnPropertiesAndEvents()
    {
        UiWidgetInfo window = catalog.Window;

        foreach (string name in new[] { "Title", "Width", "Height", "MinimumWidth", "MinimumHeight", "MaximumWidth", "MaximumHeight", "Resizable", "Decorated", "FullScreen", "AlwaysOnTop", "Transparent", "Kind", "Parent", "Icon", "Background", "Style", "Opacity", "CornerRadius", "Shadow", "BorderWidth", "BorderColor", "Padding", "ResizeBorder", "RememberGeometry" })
        {
            Assert.NotNull(window.Property(name));
        }

        foreach (string name in new[] { "Open", "Close", "Resize", "GotFocus", "LostFocus", "KeyDown", "Drop" })
        {
            Assert.True(window.Events.ContainsKey(name), name);
        }
    }

    [Fact]
    public void WindowSizeAndTitlePropertiesAreHandledByTheScriptSide()
    {
        UiWidgetInfo window = catalog.Window;

        Assert.Equal(UiWidgetPropertyTarget.Script, window.Property("Width")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Script, window.Property("Kind")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Style, window.Property("Style")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Scene, window.Property("Background")!.Target);
    }

    [Fact]
    public void WindowCloseEventHasNoPayloadFields()
        => Assert.Empty(catalog.Window.Events["Close"].Fields);

    [Theory]
    [InlineData("Width", true)]
    [InlineData("Background", true)]
    [InlineData("FontSize", true)]
    [InlineData("Transition", true)]
    [InlineData("Value", false)]
    [InlineData("Wobble", false)]
    public void StylePropertiesAreRecognized(string name, bool expected)
        => Assert.Equal(expected, catalog.IsStyleProperty(name));

    [Theory]
    [InlineData("Align", "Alignment")]
    [InlineData("AlignSelf", "Alignment")]
    [InlineData("Justify", "Justification")]
    [InlineData("Position", "PositionMode")]
    [InlineData("Overflow", "OverflowMode")]
    [InlineData("Cursor", "CursorShape")]
    [InlineData("FontStyle", "FontStyle")]
    [InlineData("TextAlign", "TextAlignment")]
    [InlineData("TextDecoration", "TextDecoration")]
    [InlineData("FontWeight", "FontWeight")]
    public void EnumerationStylePropertiesExpectTheirEnumeration(string property, string enumeration)
        => Assert.Equal(enumeration, catalog.StyleType(property)!.Enumeration!.Name);

    [Fact]
    public void NumericStylePropertiesHaveNoExpectedType()
    {
        Assert.Null(catalog.StyleType("Width"));
        Assert.Null(catalog.StyleType("Unknown"));
    }

    [Theory]
    [InlineData("Button", "Variant", "ButtonVariant")]
    [InlineData("Input", "Kind", "InputKind")]
    [InlineData("Image", "Fit", "ImageFit")]
    [InlineData("Progress", "Variant", "ProgressVariant")]
    [InlineData("ScrollView", "Axis", "ScrollAxis")]
    [InlineData("Splitter", "Orientation", "Orientation")]
    [InlineData("Divider", "Orientation", "Orientation")]
    public void EnumerationWidgetPropertiesExpectTheirEnumeration(string widget, string property, string enumeration)
        => Assert.Equal(enumeration, catalog.Find(widget)!.Property(property)!.Expected!.Enumeration!.Name);

    [Fact]
    public void TitleBarButtonsExpectAListOfWindowButtons()
        => Assert.Equal("WindowButton", catalog.Find("TitleBar")!.Property("Buttons")!.Expected!.Element!.Enumeration!.Name);

    [Fact]
    public void DropdownAndListPropertiesAreHandledByTheScriptSide()
    {
        Assert.Equal(UiWidgetPropertyTarget.Script, catalog.Find("Dropdown")!.Property("Items")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Script, catalog.Find("ListView")!.Property("Items")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Script, catalog.Find("TableView")!.Property("SortColumn")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Script, catalog.Find("TableColumn")!.Property("SortKey")!.Target);
    }

    [Fact]
    public void CommonPropertiesMapToTheirTargets()
    {
        UiWidgetInfo button = catalog.Find("Button")!;

        Assert.Equal(UiWidgetPropertyTarget.Name, button.Property("Name")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Visible, button.Property("Visible")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Enabled, button.Property("Enabled")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.Text, button.Property("Label")!.Target);
        Assert.Equal(UiWidgetPropertyTarget.ScrollY, catalog.Find("ScrollView")!.Property("ScrollY")!.Target);
    }

    [Fact]
    public void EveryRegisteredWidgetKindIsUnique()
    {
        string[] names = ["Row", "Column", "Stack", "Grid", "ScrollView", "Splitter", "TabView", "Tab", "TitleBar", "Spacer", "Divider", "Text", "Button", "Input", "TextArea", "CheckBox", "Switch", "Slider", "Dropdown", "DatePicker", "Progress", "Image", "ListView", "TableView", "TableColumn", "Canvas", "MenuBar", "Menu", "MenuItem", "Separator", "ContextMenu"];

        Assert.Equal(names.Length, names.Select(name => catalog.Find(name)!.Kind).Distinct().Count());
    }

    [Fact]
    public void WidgetInfoLooksUpPropertiesByName()
    {
        UiWidgetInfo info = new()
        {
            Name = "X",
            Kind = SceneWidgetKind.Row,
            Properties = new Dictionary<string, UiWidgetPropertyInfo> { ["A"] = new() { Name = "A" } },
            Events = new Dictionary<string, UiWidgetEventInfo>(),
        };

        Assert.NotNull(info.Property("A"));
        Assert.Null(info.Property("B"));
    }
}
