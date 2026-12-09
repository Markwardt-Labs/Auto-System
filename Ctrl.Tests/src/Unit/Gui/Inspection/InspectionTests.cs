namespace Markwardt.ControlScript.Tests;

public sealed class InspectionTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    private readonly SceneInspector inspector = new();

    private readonly SceneQuery query = new();

    [Fact]
    public void OutlineListsKindNameTextPositionSizeAndProperties()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Add").Named("AddButton");
        SceneNode input = b.Node(SceneWidgetKind.Input).Named("NameInput").With("Value", "abc").With("Placeholder", "Name");
        input.Focused = true;
        SceneNode box = b.Node(SceneWidgetKind.CheckBox, "Pause").Named("PauseCheckBox").With("Checked", true);
        box.Enabled = false;
        SceneNode window = b.Window(b.Column(button, input, box).Named("Body")).Named("Main");
        harness.Layout(window, 400, 300);

        string outline = inspector.Outline(window);

        Assert.Equal(
            "Window Main 0,0 400x300\n" +
            "  Column Body 0,0 400x105\n" +
            "    Button AddButton \"Add\" 0,0 400x41\n" +
            "    Input NameInput 0,41 400x39 Value=\"abc\" Placeholder=\"Name\" focused\n" +
            "    CheckBox PauseCheckBox \"Pause\" 0,80 400x25 Checked=true disabled\n",
            outline);
    }

    [Fact]
    public void HiddenNodesAreFlaggedAndTheirSubtreeIsSkipped()
    {
        SceneNode hidden = b.Column(b.Text("inside")).Named("Panel");
        hidden.Visible = false;
        SceneNode window = b.Window(hidden);
        harness.Layout(window, 100, 100);

        Assert.Equal("Window 0,0 100x100\n  Column Panel hidden\n", inspector.Outline(window));
    }

    [Fact]
    public void SecretValuesAreMaskedEverywhere()
    {
        SceneNode input = b.Node(SceneWidgetKind.Input).Named("Password").With("Value", "hunter2").With("Secret", true);
        SceneNode window = b.Window(input);
        harness.Layout(window, 100, 100);

        string outline = inspector.Outline(window);

        Assert.DoesNotContain("hunter2", outline, StringComparison.Ordinal);
        Assert.Contains("Value=\"*******\"", outline, StringComparison.Ordinal);
        Assert.Null(query.FindText(window, "hunter2"));
    }

    [Fact]
    public void LongTextIsCutAndEscaped()
    {
        SceneNode text = b.Text("line1\nline \"two\" " + new string('x', 200));
        SceneNode window = b.Window(text);
        harness.Layout(window, 100, 100);

        string line = inspector.Outline(window, new InspectOptions { MaximumTextLength = 20 }).Split('\n')[1];

        Assert.Contains("\\n", line, StringComparison.Ordinal);
        Assert.Contains("…", line, StringComparison.Ordinal);
        Assert.True(line.Length < 80);
    }

    [Fact]
    public void ScrollStateAndContentSizeAreShown()
    {
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).Named("Pane").With("Height", 100).Add(b.Row().With("Height", 300).With("Shrink", 0));
        scroll.ScrollY = 40;
        SceneNode window = b.Window(scroll);
        harness.Layout(window, 200, 300);

        string outline = inspector.Outline(window);

        Assert.Contains("ScrollView Pane 0,0 200x100 Scroll=0,40 Content=200x300", outline, StringComparison.Ordinal);
    }

    [Fact]
    public void UnplacedNodesAreSkippedUnlessRequestedButTabsAndColumnsStay()
    {
        SceneNode closed = b.Node(SceneWidgetKind.MenuItem, "Open");
        SceneNode menu = b.Node(SceneWidgetKind.Menu, "File").Add(closed);
        SceneNode tab1 = b.Node(SceneWidgetKind.Tab, "One").Add(b.Text("a"));
        SceneNode tab2 = b.Node(SceneWidgetKind.Tab, "Two").Add(b.Text("b"));
        SceneNode tabs = b.Node(SceneWidgetKind.TabView).With("SelectedIndex", 1).Add(tab1, tab2);
        SceneNode window = b.Window(b.Node(SceneWidgetKind.MenuBar).Add(menu), tabs);
        harness.Layout(window, 300, 300);

        string normal = inspector.Outline(window);
        string everything = inspector.Outline(window, new InspectOptions { IncludeUnplaced = true });

        Assert.DoesNotContain("MenuItem", normal, StringComparison.Ordinal);
        Assert.Contains("Tab \"One\"\n", normal, StringComparison.Ordinal);
        Assert.DoesNotContain("\"a\"", normal, StringComparison.Ordinal);
        Assert.Contains("\"b\"", normal, StringComparison.Ordinal);
        Assert.Contains("MenuItem \"Open\"", everything, StringComparison.Ordinal);
    }

    [Fact]
    public void MaximumDepthLimitsTheOutline()
    {
        SceneNode window = b.Window(b.Column(b.Text("deep")));
        harness.Layout(window, 100, 100);

        string outline = inspector.Outline(window, new InspectOptions { MaximumDepth = 1 });

        Assert.Equal(2, outline.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void DescribeReturnsAStructuredTree()
    {
        SceneNode text = b.Text("hi").Named("Greeting");
        text.Hovered = true;
        SceneNode window = b.Window(text);
        harness.Layout(window, 100, 100);

        InspectNode described = inspector.Describe(window);

        InspectNode child = Assert.Single(described.Children);
        Assert.Equal("Text", child.Kind);
        Assert.Equal("Greeting", child.Name);
        Assert.Equal("hi", child.Text);
        Assert.Equal(["hovered"], child.Flags.ToArray());
        Assert.Equal(new SceneRect(0, 0, 100, 25), child.Bounds);
    }

    [Fact]
    public void FindByNameAndTextLocateNodes()
    {
        SceneNode save = b.Node(SceneWidgetKind.Button, "Save").Named("SaveButton");
        SceneNode saveAs = b.Node(SceneWidgetKind.Button, "Save as").Named("SaveAsButton");
        SceneNode input = b.Node(SceneWidgetKind.Input).With("Value", "city").With("Placeholder", "Where");
        SceneNode window = b.Window(b.Column(saveAs, save, input));

        Assert.Same(save, query.FindByName(window, "SaveButton"));
        Assert.Null(query.FindByName(window, "Missing"));
        Assert.Same(save, query.FindText(window, "Save"));
        Assert.Same(saveAs, query.FindText(window, "as"));
        Assert.Same(input, query.FindText(window, "Where"));
        Assert.Same(input, query.FindText(window, "city"));
        Assert.Null(query.FindText(window, "nothing"));
    }

    [Fact]
    public void RepeatedNamesGiveASetInTreeOrder()
    {
        SceneNode a = b.Row().Named("Row");
        SceneNode c = b.Row().Named("Row");
        SceneNode window = b.Window(a, b.Row().Named("Other"), c);

        Assert.Equal([a, c], query.FindAllByName(window, "Row").ToArray());
        Assert.Equal(2, query.FindAll(window, node => node.Kind == SceneWidgetKind.Row && node.Name == "Row").Count);
    }

    [Fact]
    public void PathsRoundTrip()
    {
        SceneNode target = b.Node(SceneWidgetKind.Button, "x");
        SceneNode window = b.Window(b.Text("a"), b.Column(b.Text("b"), target));

        string path = query.GetPath(target);

        Assert.Equal("Window/Column[1]/Button[1]", path);
        Assert.Same(target, query.FindByPath(window, path));
        Assert.Null(query.FindByPath(window, "Window/Column[1]/Text[1]"));
        Assert.Null(query.FindByPath(window, "Window/Column[9]"));
        Assert.Null(query.FindByPath(window, "Other/Column[1]"));
        Assert.Same(window, query.FindByPath(window, "Window"));
    }

    [Fact]
    public void LayoutUsesTheInjectedTextMeasurer()
    {
        Mock<ITextMeasurer> measurer = new();
        measurer.Setup(m => m.MeasureWidth(It.IsAny<string>(), It.IsAny<SceneTextStyle>())).Returns(123);
        measurer.Setup(m => m.GetMetrics(It.IsAny<SceneTextStyle>())).Returns(new SceneFontMetrics(10, 4));
        GuiServices services = new(measurer: measurer.Object);
        SceneNode text = b.Text("anything");
        SceneNode window = b.Window(b.Row(text).With("Align", "Start"));

        services.StyleResolver.Resolve(window, services.Themes.Dark);
        services.LayoutEngine.Layout(window, 400, 300);

        Assert.Equal(123, text.Frame.Width);
        measurer.Verify(m => m.MeasureWidth("anything", It.IsAny<SceneTextStyle>()), Times.AtLeastOnce);
    }

    [Fact]
    public void AppliedPartStatesAreShownOnlyWhenAuthoredBlocksApply()
    {
        SceneNode slider = b.Node(SceneWidgetKind.Slider).Named("Volume");
        slider.PartStyle("Thumb").State(SceneState.Hover).Set("Opacity", 0.5);
        SceneNode plain = b.Node(SceneWidgetKind.Button, "Go").Named("GoButton");
        SceneNode window = b.Window(b.Column(slider, plain).With("Align", "Start")).Named("Main");
        harness.Layout(window, 400, 300);

        string quiet = inspector.Outline(window);
        slider.Hovered = true;
        plain.Hovered = true;
        harness.Layout(window, 400, 300);
        string hovered = inspector.Outline(window);

        Assert.DoesNotContain("parts=", quiet);
        Assert.Contains("hovered parts=Thumb:Hover", hovered);
        Assert.Equal(1, hovered.Split("parts=").Length - 1);
    }

    [Fact]
    public void TitleBarOutlineShowsTitleButtonsAndDragRegions()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar).With("Buttons", new[] { "Minimize", "Close" });
        SceneNode header = b.Row().Named("Header");
        header.WindowDrag = true;
        SceneNode window = b.Window(b.Column(bar, header)).With("Title", "Notes");
        harness.Layout(window, 400, 300);

        string outline = inspector.Outline(window);

        Assert.Contains("TitleBar 0,0 400x37 Title=\"Notes\" Buttons=Minimize,Close", outline);
        Assert.Contains("Row Header", outline);
        Assert.Contains(" drag", outline);
    }
}
