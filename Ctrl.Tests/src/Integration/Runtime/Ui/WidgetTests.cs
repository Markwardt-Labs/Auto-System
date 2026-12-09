namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class WidgetTests
{
    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    [Fact]
    public async Task InputValueIsTextEvenWhenGivenANumber()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Input
                  Name: Box
                  Value: 42
            """);

        Assert.Equal("42", harness.Node("Box").Properties.Get("Value", string.Empty));
    }

    [Fact]
    public async Task InputNullValueIsEmptyText()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state text = null

            window MainWindow
              Column
                Input
                  Name: Box
                  Value: text
            """);

        Assert.Equal(string.Empty, harness.Node("Box").Properties.Get("Value", "x"));
    }

    [Fact]
    public async Task InputPropertiesAreApplied()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Input "Secret"
                  Name: Box
                  Secret: true
                  ReadOnly: true
                  MaximumLength: 8
                  Kind: .Integer
            """);

        SceneNode box = harness.Node("Box");
        Assert.True(box.Properties.Get("Secret", false));
        Assert.True(box.Properties.Get("ReadOnly", false));
        Assert.Equal("Secret", box.Properties.Get("Placeholder", string.Empty));
        Assert.Equal("Integer", box.Properties.Get("Kind", string.Empty));
    }

    [Fact]
    public async Task SecretInputDoesNotLeakItsValueIntoTheOutline()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Input
                  Name: Box
                  Secret: true
                  Value: "hunter2"
            """);

        string outline = await harness.Outline();
        Assert.DoesNotContain("hunter2", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TextAreaTypingWritesBack()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state notes = ""

            window MainWindow
              Column
                TextArea
                  Name: Notes
                  Value <=> notes
            """);

        await harness.Type("Notes", "line one");
        Assert.Equal("line one", ((StringValue)harness.State("notes")).Text);
    }

    [Fact]
    public async Task ProgressValueIsAFloatEvenForIntegers()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state ratio = 0

            window MainWindow
              Column
                Progress ratio
                  Name: Bar
                Button "Half" => ratio = 0.5
            """);

        Assert.Equal(0, harness.Node("Bar").Properties.Get("Value", -1.0), 3);
        await harness.Click("HalfButton");
        Assert.Equal(0.5, harness.Node("Bar").Properties.Get("Value", -1.0), 3);
    }

    [Fact]
    public async Task ProgressWithNullValueIsIndeterminate()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Progress(null)
                  Name: Bar
            """);

        Assert.False(harness.Node("Bar").Properties.TryGet("Value", out _));
    }

    [Fact]
    public async Task SliderRangeIsApplied()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Slider
                  Name: Level
                  Minimum: 10
                  Maximum: 20
                  Step: 2
                  Value: 14
            """);

        SceneNode level = harness.Node("Level");
        Assert.Equal(10, level.Properties.Get("Minimum", 0.0), 3);
        Assert.Equal(20, level.Properties.Get("Maximum", 0.0), 3);
        Assert.Equal(14, level.Properties.Get("Value", 0.0), 3);
    }

    [Fact]
    public async Task CheckBoxAndSwitchStartFromTheirBoundState()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state active = true

            window MainWindow
              Column
                CheckBox "Box"
                  Checked <=> active
                Switch "Toggle"
                  Checked: active
            """);

        Assert.True(harness.Node("BoxCheckBox").Properties.Get("Checked", false));
        Assert.True(harness.Node("ToggleSwitch").Properties.Get("Checked", false));
    }

    [Fact]
    public async Task ImageSourceResolvesAgainstTheModuleDirectory()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Image "Assets/Logo.png"
                  Name: Logo
            """);

        Assert.Equal("/app/Assets/Logo.png", harness.Node("Logo").Properties.Get("Source", string.Empty));
    }

    [Fact]
    public async Task ImageRendersAPlaceholderForAMissingFile()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Image "missing.png"
                  Width: 40
                  Height: 40
            """);

        await harness.Outline();
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task DropdownShowsItsItemsAndTheSelectedLabel()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state choice = "b"

            window MainWindow
              Column
                Dropdown "Pick"
                  Name: Picker
                  Items: ["a", "b", "c"]
                  Value <=> choice
            """);

        SceneNode picker = harness.Node("Picker");
        Assert.Equal(["a", "b", "c"], picker.Properties.Get("Items", new List<string>()));
        Assert.Equal(1, picker.Properties.Get("SelectedIndex", -1));
        Assert.Equal("b", picker.Text);
    }

    [Fact]
    public async Task DropdownOptionsUseTheirLabels()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state choice = 2

            window MainWindow
              Column
                Dropdown
                  Name: Picker
                  Items: [DropdownOption(1, "One"), DropdownOption(2, "Two")]
                  Value <=> choice
            """);

        SceneNode picker = harness.Node("Picker");
        Assert.Equal(["One", "Two"], picker.Properties.Get("Items", new List<string>()));
        Assert.Equal("Two", picker.Text);
    }

    [Fact]
    public async Task DropdownSelectionWritesTheOptionValueNotTheLabel()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state choice = 2

            window MainWindow
              Column
                Dropdown
                  Name: Picker
                  Items: [DropdownOption(1, "One"), DropdownOption(2, "Two")]
                  Value <=> choice
            """);

        await harness.Input(UiInputKind.Select, "Picker", "One");
        Assert.Equal(1, ((IntegerValue)harness.State("choice")).Value);
    }

    [Fact]
    public async Task DropdownShowsEnumerationMembersByName()
    {
        await using UiHarness harness = await UiHarness.Script("""
            enumeration Urgency
              Low
              High

            state urgency = Urgency.High

            window MainWindow
              Column
                Dropdown
                  Name: Picker
                  Items: Urgency.Members()
                  Value <=> urgency
            """);

        Assert.Equal("High", harness.Node("Picker").Text);
        Assert.Equal(["Low", "High"], harness.Node("Picker").Properties.Get("Items", new List<string>()));
    }

    [Fact]
    public async Task DropdownItemsFollowTheState()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a"]
            state choice = "a"

            window MainWindow
              Column
                Dropdown
                  Name: Picker
                  Items: items
                  Value <=> choice
                Button "More" => items.Add("b")
            """);

        await harness.Click("MoreButton");
        Assert.Equal(["a", "b"], harness.Node("Picker").Properties.Get("Items", new List<string>()));
    }

    [Fact]
    public async Task DatePickerShowsTheBoundDayAndWritesBack()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state due = null
            state log = []

            window MainWindow
              Column
                DatePicker
                  Name: Due
                  Value <=> due
                  on Change(value) => log.Add("{value}")
            """);

        Assert.False(harness.Node("Due").Properties.TryGet("Value", out _));
        long millis = new DateTimeOffset(2026, 5, 17, 0, 0, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 5, 17))).ToUnixTimeMilliseconds();
        await harness.Input(UiInputKind.SetValue, "Due", millis.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(millis, ((IntegerValue)harness.State("due")).Value);
        Assert.Equal([millis.ToString(System.Globalization.CultureInfo.InvariantCulture)], Log(harness));
        Assert.Equal("2026-05-17", harness.Node("Due").Text);
    }

    [Fact]
    public async Task SplitterRatioIsTwoWay()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state ratio = 0.3

            window MainWindow
              Column
                Splitter
                  Name: Divider
                  Ratio <=> ratio
                  Text "left"
                  Text "right"
            """);

        Assert.Equal(0.3, harness.Node("Divider").Properties.Get("Ratio", 0.0), 3);
    }

    [Fact]
    public async Task ScrollViewScrollPositionIsWritableAndReported()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state y = 0
            state log = []

            window MainWindow
              Column
                ScrollView
                  Name: Scroller
                  Height: 80
                  ScrollY: y
                  on Scroll(event) => log.Add("{event.Y}")
                  Column
                    for index in 0..30
                      Text "line {index}"
                Button "Down" => y = 50
            """);

        await harness.Click("DownButton");
        Assert.Equal(50, harness.Node("Scroller").ScrollY, 3);
    }

    [Fact]
    public async Task ScrollWheelScrollsAndRaisesTheScrollEvent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                ScrollView
                  Name: Scroller
                  Height: 80
                  on Scroll(event) => log.Add("scrolled")
                  Column
                    for index in 0..30
                      Text "line {index}"
            """);

        await harness.Runtime.Inspector.Input(harness.WindowInstance(), new UiInputAction { Kind = UiInputKind.Scroll, Target = "Scroller", DeltaY = -3 });
        Assert.True(harness.Node("Scroller").ScrollY > 0);
        Assert.NotEmpty(Log(harness));
    }

    [Fact]
    public async Task ScrollViewScrollOffsetsAreReadableFromScriptsAndAutomationAfterAScroll()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                ScrollView
                  Name: Scroller
                  Height: 80
                  Column
                    for index in 0..30
                      Text "line {index}"
                Button "Read" => log.Add("{Scroller.ScrollX} {Scroller.ScrollY}")
                Button "Bad" => log.Add("{ReadButton.ScrollY}")
            """);

        await harness.Click("ReadButton");
        await harness.Runtime.Inspector.Input(harness.WindowInstance(), new UiInputAction { Kind = UiInputKind.Scroll, Target = "Scroller", DeltaY = -3 });
        await harness.Click("ReadButton");
        await harness.Click("BadButton");

        double scrolled = harness.Node("Scroller").ScrollY;
        Assert.True(scrolled > 0);
        NodeHandle handle = new(harness.WindowInstance(), harness.Node("Scroller"));
        Assert.Equal(scrolled, ((FloatValue)handle.GetMember("ScrollY")).Value, 3);
        Assert.Equal(["0 0", FormattableString.Invariant($"0 {scrolled}")], Log(harness).Select(line => line.Replace(".0", string.Empty)).ToArray());
        Assert.NotEmpty(harness.Failures);
    }

    [Fact]
    public async Task TabViewBuildsTabsWithTitlesAndContent()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                TabView
                  Name: Tabs
                  Tab "One"
                    Text "first"
                  Tab "Two"
                    Text "second"
            """);

        SceneNode tabs = harness.Node("Tabs");
        Assert.Equal(["One", "Two"], tabs.Children.Where(child => child.Kind == SceneWidgetKind.Tab).Select(child => child.Text));
        Assert.Equal("first", tabs.Children[0].Children[0].Text);
    }

    [Fact]
    public async Task TabViewChangeIsTheDefaultEventWithTheIndex()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                TabView => log.Add("{event.Index}")
                  Name: Tabs
                  Tab "One"
                    Text "first"
                  Tab "Two"
                    Text "second"
            """);

        await harness.Input(UiInputKind.Select, "Tabs", "Two");
        Assert.Equal(["1"], Log(harness));
    }

    [Fact]
    public async Task ListViewBuildsRowsFromItsItemTemplate()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state files = ["a.txt", "b.txt", "c.txt"]

            window MainWindow
              Column
                ListView
                  Name: Files
                  Items: files
                  ItemHeight: 24
                  item(file, index)
                    Text "{index}: {file}"
            """);

        await harness.Outline();
        List<string?> rows = [.. harness.Node("Files").Descendants().Where(node => node.Kind == SceneWidgetKind.Text).Select(node => node.Text)];
        Assert.Equal(["0: a.txt", "1: b.txt", "2: c.txt"], rows);
    }

    [Fact]
    public async Task ListViewFollowsItsItems()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state files = ["a.txt"]

            window MainWindow
              Column
                ListView
                  Name: Files
                  Items: files
                  ItemHeight: 24
                  item(file, index)
                    Text file
                Button "Add" => files.Add("b.txt")
            """);

        await harness.Click("AddButton");
        await harness.Outline();
        Assert.Equal(["a.txt", "b.txt"], harness.Node("Files").Descendants().Where(node => node.Kind == SceneWidgetKind.Text).Select(node => node.Text));
    }

    [Fact]
    public async Task ListViewVirtualizesLongLists()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state numbers = Range(0, 5000)

            window MainWindow
              Height: 300
              Column
                ListView
                  Name: Rows
                  Items: numbers
                  ItemHeight: 20
                  item(number, index)
                    Text "{number}"
            """);

        await harness.Outline();
        int built = harness.Node("Rows").Descendants().Count(node => node.Kind == SceneWidgetKind.Text);
        Assert.InRange(built, 1, 100);
    }

    [Fact]
    public async Task ListViewSelectedIndexFollowsTheState()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state files = ["a", "b", "c"]
            state current = 2

            window MainWindow
              Column
                ListView
                  Name: Files
                  Items: files
                  ItemHeight: 24
                  SelectedIndex <=> current
                  item(file, index)
                    Text file
                Button "First" => current = 0
            """);

        await harness.Outline();
        Assert.Equal(2, harness.Node("Files").Properties.Get("SelectedIndex", -1));
        await harness.Click("FirstButton");
        await harness.Outline();
        Assert.Equal(0, harness.Node("Files").Properties.Get("SelectedIndex", -1));
    }

    [Fact]
    public async Task TableViewBuildsColumnsAndRows()
    {
        await using UiHarness harness = await UiHarness.Script("""
            record Disk
              Mount: String key
              Used: Integer

            state disks = [Disk(Mount: "/", Used: 10), Disk(Mount: "/home", Used: 20)]

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: disks

                  TableColumn "Mount"
                    Value: disk => disk.Mount

                  TableColumn "Used"
                    Value: disk => disk.Used
            """);

        await harness.Outline();
        SceneNode table = harness.Node("Table");
        Assert.Equal(2, table.Children.Count(child => child.Kind == SceneWidgetKind.TableColumn));
        List<string?> texts = [.. table.Descendants().Where(node => node.Kind is SceneWidgetKind.Text or SceneWidgetKind.TableCell).Select(node => node.Text)];
        Assert.Contains("/home", texts);
        Assert.Contains("20", texts);
    }

    [Fact]
    public async Task TableViewCellTemplateBuildsCustomNodes()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [Map(name: "a", level: 1), Map(name: "b", level: 2)]

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: rows

                  TableColumn "Name"
                    Value: row => row.name

                  TableColumn "Level"
                    cell(row, index)
                      Text "L{row.level}"
            """);

        await harness.Outline();
        List<string?> texts = [.. harness.Node("Table").Descendants().Where(node => node.Kind is SceneWidgetKind.Text or SceneWidgetKind.TableCell).Select(node => node.Text)];
        Assert.Contains("L1", texts);
        Assert.Contains("L2", texts);
    }

    [Fact]
    public async Task TableViewSortChangeSortsByTheClickedHeader()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [Map(name: "b"), Map(name: "a")]
            state log = []

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: rows
                  on SortChange(columnIndex, direction) => log.Add("{columnIndex} {direction}")

                  TableColumn "Name"
                    Value: row => row.name
            """);

        await harness.Outline();
        SceneNode table = harness.Node("Table");
        SceneRect bounds = table.Bounds;
        await harness.Inject(0, window => window.InjectClick(bounds.X + 20, bounds.Y + 8));
        await harness.Settle();
        Assert.Single(Log(harness));
        Assert.StartsWith("0 ", Log(harness)[0], StringComparison.Ordinal);
        Assert.EndsWith("Ascending", Log(harness)[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task TableViewSelectionReportsItemsOrderIndex()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [Map(name: "x"), Map(name: "y")]
            state picked = null

            window MainWindow
              Column
                TableView
                  Name: Table
                  Items: rows
                  SelectedIndex <=> picked

                  TableColumn "Name"
                    Value: row => row.name
            """);

        await harness.Input(UiInputKind.Select, "Table", "1");
        Assert.Equal(1, ((IntegerValue)harness.State("picked")).Value);
    }

    [Fact]
    public async Task CanvasDrawHandlerRunsAndRecordsCommands()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Canvas
                  Name: Art
                  Height: 100
                  on Draw(canvas)
                    canvas.FillRectangle(0, 0, canvas.Width, canvas.Height, #ff0000)
                    canvas.FillCircle(20, 20, 10, #00ff00)
            """);

        await harness.Outline();
        await harness.Settle();
        Assert.True(harness.Node("Art").CanvasCommands.Count >= 2);
    }

    [Fact]
    public async Task CanvasRedrawsWhenAStateItReadsChanges()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state radius = 5

            window MainWindow
              Column
                Canvas
                  Name: Art
                  Height: 100
                  on Draw(canvas)
                    canvas.FillCircle(20, 20, radius, #00ff00)
                Button "Grow" => radius = 30
            """);

        await harness.Outline();
        CanvasCommand before = harness.Node("Art").CanvasCommands[^1];
        await harness.Click("GrowButton");
        CanvasCommand after = harness.Node("Art").CanvasCommands[^1];
        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task CanvasRendersItsPixels()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Width: 120
              Height: 120
              Column
                Canvas
                  Name: Art
                  Grow: 1
                  on Draw(canvas)
                    canvas.FillRectangle(0, 0, canvas.Width, canvas.Height, #ff0000)
            """);

        ReadOnlyMemory<byte> png = await harness.Screenshot();
        using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
        SkiaSharp.SKColor pixel = bitmap.GetPixel(60, 60);
        Assert.Equal(255, pixel.Red);
        Assert.Equal(0, pixel.Green);
    }

    [Fact]
    public async Task MenuBarBuildsMenusAndItems()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              MenuBar
                Menu "File"
                  MenuItem "Open"
                  Separator
                  MenuItem "Quit"
              Column
                Text "x"
            """);

        string outline = await harness.Outline();
        Assert.Contains("MenuBar", outline, StringComparison.Ordinal);
        Assert.Contains("File", outline, StringComparison.Ordinal);
        Assert.Equal(3, harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Menu).Children.Count);
    }

    [Fact]
    public async Task MenuItemCheckedFollowsState()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state compact = false

            window MainWindow
              MenuBar
                Menu "View"
                  MenuItem "Compact"
                    Checked: compact
                    on Click => compact = !compact
              Column
                Text "x"
            """);

        Assert.False(harness.Node("CompactMenuItem").Properties.Get("Checked", true));
        await harness.Click("View");
        await harness.Click("CompactMenuItem");
        Assert.True(harness.Node("CompactMenuItem").Properties.Get("Checked", false));
    }

    [Fact]
    public async Task ContextMenuOpensOnRightClick()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              Column
                Row
                  Name: Target
                  Height: 40
                  ContextMenu
                    MenuItem "Delete" => log.Add("deleted")
            """);

        await harness.Input(UiInputKind.RightClick, "Target");
        await harness.Click("DeleteMenuItem");
        Assert.Equal(["deleted"], Log(harness));
    }

    [Fact]
    public async Task GridColumnsAndSpansAreApplied()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Grid
                  Name: Cells
                  Columns: 2
                  Text "a"
                  Text "b"
                  Text "c"
                    ColumnSpan: 2
            """);

        await harness.Outline();
        Assert.Equal(2, harness.Node("Cells").Properties.Get("Columns", 0));
        SceneNode third = harness.Node("Cells").Children[2];
        Assert.True(third.Bounds.Width > harness.Node("Cells").Children[0].Bounds.Width);
    }

    [Fact]
    public async Task StackOverlaysItsChildren()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Stack
                  Name: Layers
                  Height: 50
                  Text "bottom"
                  Text "top"
            """);

        await harness.Outline();
        SceneNode layers = harness.Node("Layers");
        Assert.Equal(layers.Children[0].Bounds.Y, layers.Children[1].Bounds.Y, 3);
    }

    [Fact]
    public async Task SpacerGrowsAndDividerIsThin()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Width: 300
              Column
                Row
                  Name: Line
                  Text "a"
                  Spacer
                  Text "b"
                Divider
                  Name: Rule
            """);

        await harness.Outline();
        SceneNode line = harness.Node("Line");
        Assert.True(line.Children[2].Bounds.X > 200);
        Assert.True(harness.Node("Rule").Bounds.Height <= 2);
    }

    [Fact]
    public async Task ComputedAndMissingWidgetPropertiesAreReportedNotThrown()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "A"
                  Variant: .Nonsense
            """);

        Assert.NotEmpty(harness.WindowInstance().Errors);
        Assert.Contains("Nonsense", harness.WindowInstance().Errors[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ButtonWithChildNodesUsesThemInsteadOfItsLabel()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Label"
                  Name: Fancy
                  Row
                    Text "child"
            """);

        Assert.Single(harness.Node("Fancy").Children);
    }

    [Fact]
    public async Task ButtonVariantEnumerationIsApplied()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "A"
                  Variant: .Danger
                Button "B"
                  Variant: ButtonVariant.Flat
            """);

        Assert.Equal("Danger", harness.Node("AButton").Properties.Get("Variant", string.Empty));
        Assert.Equal("Flat", harness.Node("BButton").Properties.Get("Variant", string.Empty));
    }

    [Fact]
    public async Task EveryWidgetOfTheLibraryCanBeInstantiated()
    {
        string[] lines =
        [
            "Row", "Column", "Stack", "Grid", "ScrollView", "Spacer", "Divider", "Text \"t\"", "Button \"b\"", "Input", "TextArea", "CheckBox \"c\"", "Switch \"s\"",
            "Slider", "Dropdown", "DatePicker", "Progress 0.5", "Image \"x.png\"", "Canvas", "TabView", "Splitter",
        ];
        foreach (string line in lines)
        {
            await using UiHarness harness = await UiHarness.Script($"window MainWindow\n  Column\n    {line}\n");
            Assert.Empty(harness.WindowInstance().Errors);
            Assert.Single(harness.WindowInstance().Root.Children[0].Children);
        }
    }
}
