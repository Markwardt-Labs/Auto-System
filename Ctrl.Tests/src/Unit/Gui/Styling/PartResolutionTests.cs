namespace Markwardt.ControlScript.Tests;

public sealed class PartResolutionTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    private ComputedStyle Resolve(SceneNode node, SceneTheme? theme = null, SceneStyleSheet? sheet = null)
    {
        harness.Resolver.Resolve(node.Root, theme ?? harness.Theme, sheet);
        return node.Computed;
    }

    private SceneStyle SliderTypeStyle(string part, string property, object value)
    {
        SceneStyle style = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Slider });
        style.Part(part).Properties.Set(property, value);
        return style;
    }

    [Fact]
    public void WidgetsResolveTheirDocumentedPartsWithThemeDefaults()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        b.Window(slider);

        ComputedStyle style = Resolve(slider);

        Assert.Equal(["Fill", "Thumb", "Track"], style.Parts.Keys.Order().ToArray());
        Assert.Equal(harness.Theme.Color("Border"), style.Part("Track").BackgroundColor);
        Assert.Equal(harness.Theme.Color("Accent"), style.Part("Fill").BackgroundColor);
        Assert.Equal(SceneColor.White, style.Part("Thumb").BackgroundColor);
        Assert.Equal(2, style.Part("Thumb").BorderWidth);
    }

    [Fact]
    public void PartCatalogMatchesTheDocumentedTable()
    {
        StylePartCatalog catalog = new();

        Assert.Equal(["Label"], catalog.PartsOf(SceneWidgetKind.Button));
        Assert.Equal(["Box", "Mark", "Label"], catalog.PartsOf(SceneWidgetKind.CheckBox));
        Assert.Equal(["Track", "Thumb", "Label"], catalog.PartsOf(SceneWidgetKind.Switch));
        Assert.Equal(["Track", "Fill", "Thumb"], catalog.PartsOf(SceneWidgetKind.Slider));
        Assert.Equal(["Track", "Fill"], catalog.PartsOf(SceneWidgetKind.Progress));
        Assert.Equal(["Placeholder", "Caret", "Selection"], catalog.PartsOf(SceneWidgetKind.Input));
        Assert.Equal(["Placeholder", "Caret", "Selection"], catalog.PartsOf(SceneWidgetKind.TextArea));
        Assert.Equal(["Arrow", "Popup", "Item"], catalog.PartsOf(SceneWidgetKind.Dropdown));
        Assert.Equal(["Popup", "Day"], catalog.PartsOf(SceneWidgetKind.DatePicker));
        Assert.Equal(["Header", "Tab", "Panel"], catalog.PartsOf(SceneWidgetKind.TabView));
        Assert.Equal(["Header", "Row", "Cell"], catalog.PartsOf(SceneWidgetKind.TableView));
        Assert.Equal(["Row"], catalog.PartsOf(SceneWidgetKind.ListView));
        Assert.Equal(["Track", "Thumb"], catalog.PartsOf(SceneWidgetKind.ScrollView));
        Assert.Equal(["Handle"], catalog.PartsOf(SceneWidgetKind.Splitter));
        Assert.Equal(["Item", "Popup", "Separator"], catalog.PartsOf(SceneWidgetKind.MenuBar));
        Assert.Equal(["Item", "Popup", "Separator"], catalog.PartsOf(SceneWidgetKind.Menu));
        Assert.Equal(["Item", "Popup", "Separator"], catalog.PartsOf(SceneWidgetKind.ContextMenu));
        Assert.Equal(["Title", "Button"], catalog.PartsOf(SceneWidgetKind.TitleBar));
        Assert.Equal(["Client"], catalog.PartsOf(SceneWidgetKind.Window));
        Assert.Empty(catalog.PartsOf(SceneWidgetKind.Row));
    }

    [Fact]
    public void WidgetNamesMapToKindsForTargets()
    {
        StylePartCatalog catalog = new();

        Assert.True(catalog.TryGetKind("Button", out SceneWidgetKind kind));
        Assert.Equal(SceneWidgetKind.Button, kind);
        Assert.True(catalog.TryGetKind("Window", out _));
        Assert.True(catalog.TryGetKind("TableColumn", out _));
        Assert.False(catalog.TryGetKind("TableRow", out _));
        Assert.False(catalog.TryGetKind("Nope", out _));
        Assert.False(catalog.TryGetKind("button", out _));
    }

    [Fact]
    public void NodePartBlockOverridesTheDefaultAndKeepsTheRest()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        slider.PartStyle("Thumb").Properties.Set("Background", "#ff0000");
        slider.PartStyle("Thumb").Properties.Set("Width", 24);
        b.Window(slider);

        ComputedStyle thumb = Resolve(slider).Part("Thumb");

        Assert.Equal(SceneColor.Parse("#ff0000"), thumb.BackgroundColor);
        Assert.Equal(24, thumb.Width.Value);
        Assert.Equal(2, thumb.BorderWidth);
    }

    [Fact]
    public void PartBlocksFollowTheSameCascadeAsTheNode()
    {
        SceneStyle themeStyle = SliderTypeStyle("Thumb", "Opacity", 0.1);
        SceneStyle topStyle = SliderTypeStyle("Thumb", "Opacity", 0.2);
        SceneStyle localStyle = SliderTypeStyle("Thumb", "Opacity", 0.3);
        SceneStyle named = new("Fancy", new SceneStyleTarget { Kind = SceneWidgetKind.Slider });
        named.Part("Thumb").Properties.Set("Opacity", 0.4);
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        SceneNode window = b.Window(slider);
        SceneTheme theme = harness.Theme.Extend("Styled", new Dictionary<string, object>(), [themeStyle]);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(topStyle);

        Assert.Equal(0.1, Resolve(slider, theme).Part("Thumb").Opacity);
        Assert.Equal(0.2, Resolve(slider, theme, sheet).Part("Thumb").Opacity);
        window.LocalStyles.Add(localStyle);
        Assert.Equal(0.3, Resolve(slider, theme, sheet).Part("Thumb").Opacity);
        slider.Styles.Add(named);
        Assert.Equal(0.4, Resolve(slider, theme, sheet).Part("Thumb").Opacity);
        slider.PartStyle("Thumb").Properties.Set("Opacity", 0.5);
        Assert.Equal(0.5, Resolve(slider, theme, sheet).Part("Thumb").Opacity);
    }

    [Fact]
    public void NestedStateBlocksOfAPartApplyWhileTheNodeIsInThatState()
    {
        SceneStyle style = new("Fancy", new SceneStyleTarget { Kind = SceneWidgetKind.Slider });
        style.Part("Thumb").Properties.Set("Background", "#111111");
        style.Part("Thumb").State(SceneState.Hover).Set("Background", "#222222");
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        slider.Styles.Add(style);
        slider.PartStyle("Thumb").State(SceneState.Pressed).Set("Background", "#333333");
        b.Window(slider);

        Assert.Equal(SceneColor.Parse("#111111"), Resolve(slider).Part("Thumb").BackgroundColor);
        slider.Hovered = true;
        Assert.Equal(SceneColor.Parse("#222222"), Resolve(slider).Part("Thumb").BackgroundColor);
        slider.Pressed = true;
        Assert.Equal(SceneColor.Parse("#333333"), Resolve(slider).Part("Thumb").BackgroundColor);
    }

    [Fact]
    public void ActivePartStatesListOnlyAuthoredBlocks()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        slider.PartStyle("Thumb").State(SceneState.Hover).Set("Opacity", 0.5);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        b.Window(slider, button);
        slider.Hovered = true;
        button.Hovered = true;

        Resolve(slider);

        Assert.Equal([SceneState.Hover], slider.Computed.ActivePartStates["Thumb"].ToArray());
        Assert.Empty(button.Computed.ActivePartStates);
    }

    [Fact]
    public void CheckedActivatesTheSelectedBlockOfTheBoxAndTheSwitchTrack()
    {
        SceneNode box = b.Node(SceneWidgetKind.CheckBox, "Pause");
        SceneNode toggle = b.Node(SceneWidgetKind.Switch, "Dark");
        b.Window(box, toggle);

        Resolve(box);
        Assert.Equal(harness.Theme.Color("Surface"), box.Computed.Part("Box").BackgroundColor);
        Assert.Equal(harness.Theme.Color("Border").Mix(harness.Theme.Color("Text"), 0.2), toggle.Computed.Part("Track").BackgroundColor);

        box.Properties.Set("Checked", true);
        toggle.Properties.Set("Checked", true);
        Resolve(box);
        Assert.Equal(harness.Theme.Color("Accent"), box.Computed.Part("Box").BackgroundColor);
        Assert.Equal(0, box.Computed.Part("Box").BorderWidth);
        Assert.Equal(harness.Theme.Color("Accent"), toggle.Computed.Part("Track").BackgroundColor);
    }

    [Fact]
    public void PartsInheritTextPropertiesFromTheNodeAndCanOverrideThem()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go").With("FontSize", 30);
        button.PartStyle("Label").Properties.Set("FontWeight", "Bold");
        button.PartStyle("Label").Properties.Set("Color", "#00ff00");
        b.Window(button);

        ComputedStyle label = Resolve(button).Part("Label");

        Assert.Equal(30, label.FontSize);
        Assert.Equal(700, label.FontWeight);
        Assert.Equal(SceneColor.Parse("#00ff00"), label.Color);
        Assert.Equal(harness.Theme.Color("Text"), Resolve(button).Color);
    }

    [Fact]
    public void RowPartOfAListViewStylesItsRowsWithTheirOwnStates()
    {
        SceneNode item = b.Node(SceneWidgetKind.ListItem, "one");
        SceneNode list = b.Node(SceneWidgetKind.ListView).Add(item);
        list.PartStyle("Row").Properties.Set("PaddingHorizontal", 20);
        list.PartStyle("Row").State(SceneState.Selected).Set("Background", "#445566");
        b.Window(list);

        Assert.Equal(20, Resolve(item).Padding.Left);
        Assert.Null(item.Computed.BackgroundColor);
        item.Selected = true;
        Assert.Equal(SceneColor.Parse("#445566"), Resolve(item).BackgroundColor);
    }

    [Fact]
    public void RowAndCellPartsOfATableReachTheirNodes()
    {
        SceneNode cell = b.Node(SceneWidgetKind.TableCell, "x");
        SceneNode row = b.Node(SceneWidgetKind.TableRow).Add(cell);
        SceneNode table = b.Node(SceneWidgetKind.TableView).Add(row);
        table.PartStyle("Row").Properties.Set("Opacity", 0.8);
        table.PartStyle("Cell").Properties.Set("PaddingHorizontal", 3);
        b.Window(table);

        Resolve(table);

        Assert.Equal(0.8, row.Computed.Opacity);
        Assert.Equal(3, cell.Computed.Padding.Left);
        Assert.Equal(1, cell.Computed.Opacity);
    }

    [Fact]
    public void ItemPartOfAMenuReachesItsItemsAndNestedMenus()
    {
        SceneNode item = b.Node(SceneWidgetKind.MenuItem, "Open");
        SceneNode nested = b.Node(SceneWidgetKind.Menu, "More").Add(b.Node(SceneWidgetKind.MenuItem, "Deep"));
        SceneNode menu = b.Node(SceneWidgetKind.Menu, "File").Add(item, nested);
        SceneNode bar = b.Node(SceneWidgetKind.MenuBar).Add(menu);
        bar.PartStyle("Item").Properties.Set("Opacity", 0.7);
        b.Window(bar);

        Resolve(bar);

        Assert.Equal(0.7, menu.Computed.Opacity);
        Assert.Equal(0.7, nested.Computed.Opacity);
        Assert.Equal(0.7, item.Computed.Opacity);
        Assert.Equal(0.7, nested.Children[0].Computed.Opacity);
    }

    [Fact]
    public void PopupPartOfAMenuBarReachesTheMenusItOwns()
    {
        SceneNode menu = b.Node(SceneWidgetKind.Menu, "File");
        SceneNode bar = b.Node(SceneWidgetKind.MenuBar).Add(menu);
        bar.PartStyle("Popup").Properties.Set("Background", "#102030");
        b.Window(bar);

        Resolve(bar);

        Assert.Equal(SceneColor.Parse("#102030"), menu.Computed.Part("Popup").BackgroundColor);
    }

    [Fact]
    public void TabPartDependsOnWhetherTheTabIsSelected()
    {
        SceneNode first = b.Node(SceneWidgetKind.Tab, "One");
        SceneNode second = b.Node(SceneWidgetKind.Tab, "Two");
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).Add(first, second).With("SelectedIndex", 1);
        tabs.PartStyle("Tab").State(SceneState.Selected).Set("Background", "#0a0b0c");
        b.Window(tabs);

        Resolve(tabs);

        Assert.Null(first.Computed.Part("Tab").BackgroundColor);
        Assert.Equal(SceneColor.Parse("#0a0b0c"), second.Computed.Part("Tab").BackgroundColor);
        Assert.Equal(600, second.Computed.Part("Tab").FontWeight);
        Assert.Equal(harness.Theme.Color("TextMuted"), first.Computed.Part("Tab").Color);
    }

    [Fact]
    public void PanelPartOfATabViewStylesTheTabContent()
    {
        SceneNode tab = b.Node(SceneWidgetKind.Tab, "One");
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).Add(tab);
        tabs.PartStyle("Panel").Properties.Set("Padding", 11);
        b.Window(tabs);

        Assert.Equal(11, Resolve(tab).Padding.Top);
    }

    [Fact]
    public void ValidatorListsThePartsOfTheWidgetForAnUnknownPart()
    {
        StyleValidator validator = new(new StylePartCatalog());

        StyleDiagnostic? problem = validator.ValidatePart(SceneWidgetKind.Slider, "Handle");

        Assert.NotNull(problem);
        Assert.Equal("E0416", problem.Code);
        Assert.Equal(["Track", "Fill", "Thumb"], problem.Candidates.ToArray());
        Assert.Contains("Track, Fill, Thumb", problem.Message);
        Assert.Null(validator.ValidatePart(SceneWidgetKind.Slider, "Thumb"));
        Assert.Contains("no parts", validator.ValidatePart(SceneWidgetKind.Row, "Thumb")!.Message);
    }

    [Fact]
    public void ValidatorChecksNodePartsAndTypeStyleParts()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider);
        slider.PartStyle("Handle").Properties.Set("Width", 1);
        slider.PartStyle("Thumb").Properties.Set("Width", 1);
        SceneNode window = b.Window(slider);
        SceneStyle typeStyle = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        typeStyle.Part("Thumb").Properties.Set("Width", 1);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(typeStyle);
        StyleValidator validator = new(new StylePartCatalog());

        IReadOnlyList<StyleDiagnostic> diagnostics = validator.Validate(window, sheet);

        Assert.Equal(2, diagnostics.Count);
        Assert.All(diagnostics, diagnostic => Assert.Equal("E0416", diagnostic.Code));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Subject == "Button" && diagnostic.Candidates.SequenceEqual(["Label"]));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Subject == "Slider");
    }

    [Fact]
    public void ReconcilerCopiesPartBlocksAndTargets()
    {
        SceneNode current = b.Window(b.Node(SceneWidgetKind.Slider));
        SceneNode desired = new(current.Key, SceneWidgetKind.Window);
        SceneNode child = new(current.Children[0].Key, SceneWidgetKind.Slider);
        child.PartStyle("Thumb").Properties.Set("Width", 30);
        child.WindowDrag = true;
        desired.AddChild(child);
        SceneStyle local = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        desired.LocalStyles.Add(local);

        new SceneReconciler().Reconcile(current, desired);

        SceneNode slider = current.Children[0];
        Assert.Equal(30, Resolve(slider).Part("Thumb").Width.Value);
        Assert.True(slider.WindowDrag);
        Assert.Same(local, Assert.Single(current.LocalStyles));
        child.PartStyle("Thumb").Properties.Remove("Width");
        desired.RemoveChild(child);
        SceneNode again = new(slider.Key, SceneWidgetKind.Slider);
        desired.AddChild(again);
        new SceneReconciler().Reconcile(current, desired);
        Assert.Empty(slider.PartStyles);
    }
}
