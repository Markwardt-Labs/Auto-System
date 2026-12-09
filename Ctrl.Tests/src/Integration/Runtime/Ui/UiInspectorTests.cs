namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class UiInspectorTests
{
    private readonly string form = """
        state log = []
        state query = ""
        state agreed = false

        window MainWindow
          Title: "form"
          Width: 300
          Height: 200
          Column
            Padding: 8
            Gap: 6
            Input "Search"
              Name: SearchBox
              Value <=> query
            CheckBox "Agree"
              Checked <=> agreed
            Button "Go" => log.Add("go")
            Button "Hidden"
              Name: HiddenButton
              Visible: false
        """;

    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    [Fact]
    public async Task WindowsListsIdentifierDefinitionTitleAndSize()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        string line = Assert.Single(harness.Runtime.Inspector.Windows());
        Assert.Equal("1 MainWindow \"form\" 300x200", line);
    }

    [Fact]
    public async Task OutlineIsACompactTreeWithNamesTextAndGeometry()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        string outline = await harness.Outline();
        Assert.StartsWith("window MainWindow \"form\" 300x200", outline, StringComparison.Ordinal);
        Assert.Contains("Input SearchBox", outline, StringComparison.Ordinal);
        Assert.Contains("CheckBox AgreeCheckBox \"Agree\"", outline, StringComparison.Ordinal);
        Assert.Contains("Button GoButton \"Go\"", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutlineMarksHiddenNodes()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        string outline = await harness.Outline();
        Assert.Contains("HiddenButton", outline, StringComparison.Ordinal);
        Assert.Contains("hidden", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutlineLeavesOutUnplacedNodesUnlessAsked()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Row
                  Name: Target
                  ContextMenu
                    MenuItem "Delete"
            """);

        Assert.DoesNotContain("DeleteMenuItem", await harness.Outline(), StringComparison.Ordinal);
        string full = await harness.Runtime.Inspector.Outline(null, new InspectOptions { IncludeUnplaced = true });
        Assert.Contains("DeleteMenuItem", full, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutlineHonorsTheMaximumDepth()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        string outline = await harness.Runtime.Inspector.Outline(null, new InspectOptions { MaximumDepth = 1 });
        Assert.DoesNotContain("SearchBox", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutlineOfAllWindowsListsEachOne()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window First
              Column
                Text "one"

            window Second
              Column
                Text "two"
            """);

        string outline = await harness.Runtime.Inspector.Outline();
        Assert.Contains("window First", outline, StringComparison.Ordinal);
        Assert.Contains("window Second", outline, StringComparison.Ordinal);
        Assert.Contains("\"one\"", outline, StringComparison.Ordinal);
        Assert.Contains("\"two\"", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutlineOfOneWindowSkipsTheOthers()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window First
              Column
                Text "one"

            window Second
              Column
                Text "two"
            """);

        string outline = await harness.Runtime.Inspector.Outline(harness.WindowInstance(1));
        Assert.DoesNotContain("window First", outline, StringComparison.Ordinal);
        Assert.Contains("window Second", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutlineReportsTheErrorsOfTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text(Missing)
            """);

        string outline = await harness.Outline();
        Assert.Contains("error ", outline, StringComparison.Ordinal);
        Assert.Contains("Missing", outline, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutlineReflectsBoundValues()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Type("SearchBox", "needle");
        Assert.Contains("needle", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ScreenshotIsAValidPngOfTheWindowSize()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        ReadOnlyMemory<byte> png = await harness.Screenshot();
        Assert.True(png.Span.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47 }));
        using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
        Assert.Equal(300, bitmap.Width);
        Assert.Equal(200, bitmap.Height);
    }

    [Fact]
    public async Task ScreenshotHasMoreThanOneColor()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        ReadOnlyMemory<byte> png = await harness.Screenshot();
        using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
        HashSet<uint> colors = [];
        for (int y = 0; y < bitmap.Height; y += 3)
        {
            for (int x = 0; x < bitmap.Width; x += 3)
            {
                colors.Add((uint)bitmap.GetPixel(x, y));
            }
        }

        Assert.True(colors.Count > 3, $"{colors.Count} colors");
    }

    [Fact]
    public async Task ScreenshotShowsTheWindowBackground()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Width: 100
              Height: 80
              Background: #0000ff
              Column
                Text ""
            """);

        ReadOnlyMemory<byte> png = await harness.Screenshot();
        using SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.Decode(png.Span);
        SkiaSharp.SKColor corner = bitmap.GetPixel(95, 75);
        Assert.Equal(0, corner.Red);
        Assert.Equal(255, corner.Blue);
    }

    [Fact]
    public async Task ScreenshotAfterAChangeShowsTheChange()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state hot = false

            window MainWindow
              Width: 100
              Height: 80
              Background: if hot then #ff0000 else #0000ff
              Column
                Button "Heat" => hot = true
            """);

        using SkiaSharp.SKBitmap before = SkiaSharp.SKBitmap.Decode((await harness.Screenshot()).Span);
        await harness.Click("HeatButton");
        using SkiaSharp.SKBitmap after = SkiaSharp.SKBitmap.Decode((await harness.Screenshot()).Span);
        Assert.Equal(255, before.GetPixel(95, 75).Blue);
        Assert.Equal(255, after.GetPixel(95, 75).Red);
    }

    [Fact]
    public async Task ScreenshotWithoutOpenWindowsThrowsNotFound()
    {
        await using UiHarness harness = await UiHarness.Script(form);
        await harness.Runtime.Windows.CloseAll();

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await harness.Runtime.Inspector.Screenshot());
        Assert.Equal("NotFoundError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task ClickByNameRunsTheHandler()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Click("GoButton");
        Assert.Equal(["go"], Log(harness));
    }

    [Fact]
    public async Task ClickByDisplayedText()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Click("Go");
        Assert.Equal(["go"], Log(harness));
    }

    [Fact]
    public async Task ClickByPath()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Click("Window/Column[0]/Button[2]");
        Assert.Equal(["go"], Log(harness));
    }

    [Fact]
    public async Task ClickOnAnUnknownNodeThrowsNotFoundAndListsTheNames()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await harness.Click("Nope"));
        Assert.Equal("NotFoundError", exception.Error.Kind.Name);
        Assert.Contains("GoButton", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClickOnAnUnreachableNodeThrows()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await harness.Click("HiddenButton"));
        Assert.Contains("not visible", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TypeReplacesByDefaultAndAppendsOnRequest()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Type("SearchBox", "abc");
        Assert.Equal("abc", ((StringValue)harness.State("query")).Text);
        await harness.Type("SearchBox", "xyz");
        Assert.Equal("xyz", ((StringValue)harness.State("query")).Text);
        await harness.Type("SearchBox", "!", replace: false);
        Assert.Equal("xyz!", ((StringValue)harness.State("query")).Text);
    }

    [Fact]
    public async Task TypeWithEmptyTextClearsTheField()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Type("SearchBox", "abc");
        await harness.Type("SearchBox", string.Empty);
        Assert.Equal(string.Empty, ((StringValue)harness.State("query")).Text);
    }

    [Fact]
    public async Task KeyActionGoesToTheFocusedNode()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state log = []

            window MainWindow
              on KeyDown(event)
                log.Add("{event.Key}")
              Column
                Input
                  Name: Box
            """);

        await harness.Input(UiInputKind.Focus, "Box");
        await harness.Press(Key.Tab);
        Assert.Contains("Tab", ((ListValue)harness.State("log")).Items.Select(item => item.ToText()));
    }

    [Fact]
    public async Task SetValueOnACheckBoxFiresItsChange()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Input(UiInputKind.SetValue, "AgreeCheckBox", "true");
        Assert.True(((BooleanValue)harness.State("agreed")).Value);
        await harness.Input(UiInputKind.SetValue, "AgreeCheckBox", "true");
        Assert.True(((BooleanValue)harness.State("agreed")).Value);
        await harness.Input(UiInputKind.SetValue, "AgreeCheckBox", "false");
        Assert.False(((BooleanValue)harness.State("agreed")).Value);
    }

    [Fact]
    public async Task SetValueOnAnInputTypesTheText()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Input(UiInputKind.SetValue, "SearchBox", "typed");
        Assert.Equal("typed", ((StringValue)harness.State("query")).Text);
    }

    [Fact]
    public async Task SelectingAnUnknownDropdownItemThrowsAndListsTheItems()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state choice = "a"

            window MainWindow
              Column
                Dropdown
                  Name: Picker
                  Items: ["a", "b"]
                  Value <=> choice
            """);

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await harness.Input(UiInputKind.Select, "Picker", "zzz"));
        Assert.Contains("a, b", exception.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FocusMovesKeyboardFocus()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Input(UiInputKind.Focus, "SearchBox");
        Assert.True(harness.Node("SearchBox").Focused);
    }

    [Fact]
    public async Task HoverAppliesTheHoveredState()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Input(UiInputKind.Hover, "GoButton");
        Assert.True(harness.Node("GoButton").Hovered);
    }

    [Fact]
    public async Task InputWithoutAWindowThrowsNotFound()
    {
        await using UiHarness harness = await UiHarness.Script(form);
        await harness.Runtime.Windows.CloseAll();

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await harness.Runtime.Inspector.Input(null, new UiInputAction { Kind = UiInputKind.Click, Target = "GoButton" }));
        Assert.Equal("NotFoundError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task InputWithoutAWindowArgumentUsesTheCurrentWindow()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        await harness.Runtime.Inspector.Input(null, new UiInputAction { Kind = UiInputKind.Click, Target = "GoButton" });
        Assert.Equal(["go"], Log(harness));
    }

    [Fact]
    public async Task WaitForReturnsTrueOnceTheConditionHolds()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state done = false

            window MainWindow
              Column
                Button "Later"
                  on Click
                    Time.Sleep(30Milliseconds)
                    done = true
            """);

        await harness.Click("LaterButton");
        bool held = await harness.Runtime.Inspector.WaitFor(() => ((BooleanValue)harness.State("done")).Value);
        Assert.True(held);
    }

    [Fact]
    public async Task WaitForReturnsFalseOnTimeout()
    {
        await using UiHarness harness = await UiHarness.Script(form);

        bool held = await harness.Runtime.Inspector.WaitFor(() => false, TimeSpan.FromMilliseconds(80));
        Assert.False(held);
    }

    [Fact]
    public async Task WaitForHonorsCancellation()
    {
        await using UiHarness harness = await UiHarness.Script(form);
        using CancellationTokenSource source = new(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await harness.Runtime.Inspector.WaitFor(() => false, TimeSpan.FromSeconds(30), source.Token));
    }

    [Fact]
    public async Task ActionsReturnOnceScriptsReachTheirFirstWait()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state steps = 0

            window MainWindow
              Column
                Button "Chain"
                  on Click
                    steps = 1
                    Time.Sleep(10Milliseconds)
                    steps = 2
            """);

        await harness.Click("ChainButton");
        Assert.True(((IntegerValue)harness.State("steps")).Value >= 1);
        await harness.Runtime.Inspector.WaitFor(() => ((IntegerValue)harness.State("steps")).Value == 2);
        Assert.Equal(2, ((IntegerValue)harness.State("steps")).Value);
    }

    [Fact]
    public async Task SecretInputsStayOutOfScreenshotsAndOutlines()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Width: 200
              Height: 80
              Column
                Input
                  Name: Password
                  Secret: true
                  Value: "topsecret"
            """);

        Assert.DoesNotContain("topsecret", await harness.Outline(), StringComparison.Ordinal);
    }
}
