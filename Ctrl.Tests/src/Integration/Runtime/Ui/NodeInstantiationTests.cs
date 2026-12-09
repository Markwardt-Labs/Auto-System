namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class NodeInstantiationTests
{
    [Fact]
    public async Task WindowRootIsAWindowNodeWithItsContentInAColumn()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "Hello"
            """);

        IWindowInstance window = harness.WindowInstance();
        Assert.Equal(SceneWidgetKind.Window, window.Root.Kind);
        Assert.Single(window.Root.Children);
        Assert.Equal(SceneWidgetKind.Column, window.Root.Children[0].Kind);
        Assert.Equal("Hello", window.Root.Children[0].Children[0].Text);
    }

    [Fact]
    public async Task ShorthandLiteralArgumentBecomesThePrimaryProperty()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "Hi"
                Button "Save"
                Input "Search"
            """);

        Assert.Equal("Hi", harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Text).Text);
        Assert.Equal("Save", harness.Node("SaveButton").Text);
        Assert.Equal("Search", harness.Node("SearchInput").Properties.Get("Placeholder", string.Empty));
    }

    [Fact]
    public async Task PrimaryArgumentAndPropertyLineMeanTheSame()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text
                  Text: "From a property"
                Text("From a call")
            """);

        List<string?> texts = [.. harness.WindowInstance().Root.Descendants().Where(node => node.Kind == SceneWidgetKind.Text).Select(node => node.Text)];
        Assert.Equal(["From a property", "From a call"], texts);
    }

    [Theory]
    [InlineData("Button \"Add\"", "AddButton")]
    [InlineData("Input \"City\"", "CityInput")]
    [InlineData("CheckBox \"Pause\"", "PauseCheckBox")]
    [InlineData("Button \"Save as new\"", "SaveAsNewButton")]
    [InlineData("Switch \"Dark mode\"", "DarkModeSwitch")]
    [InlineData("Text \"Count: 0\"", "Count0Text")]
    public async Task NodesWithLiteralLabelsAreNamedAutomatically(string line, string expected)
    {
        await using UiHarness harness = await UiHarness.Script($"window MainWindow\n  Column\n    {line}\n");

        Assert.NotNull(harness.Node(expected));
    }

    [Fact]
    public async Task CollidingAutomaticNamesGetANumberInTreeOrder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Add"
                Button "Add"
                Button "Add"
            """);

        IWindowInstance window = harness.WindowInstance();
        Assert.Single(window.Names.Find("AddButton"));
        Assert.Single(window.Names.Find("AddButton2"));
        Assert.Single(window.Names.Find("AddButton3"));
        Assert.True(window.Names.Find("AddButton").First().Bounds.Y <= window.Names.Find("AddButton2").First().Bounds.Y);
    }

    [Fact]
    public async Task NodesWithComputedLabelsAreNotNamedAutomatically()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state label = "Go"

            window MainWindow
              Column
                Button label
                Button("Run {label}")
            """);

        IWindowInstance window = harness.WindowInstance();
        Assert.Empty(window.Names.Names);
    }

    [Fact]
    public async Task NameOverridesTheAutomaticName()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Add"
                  Name: Adder
            """);

        IWindowInstance window = harness.WindowInstance();
        Assert.Single(window.Names.Find("Adder"));
        Assert.Empty(window.Names.Find("AddButton"));
    }

    [Fact]
    public async Task NamedNodeIsReachableFromScriptByItsName()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Input
                  Name: SearchBox
                  Value: "abc"

            function ReadBox() => MainWindow.SearchBox.Value
            """);

        await harness.OnScheduler(async () =>
        {
            ScriptValue value = await harness.Program.CallFunction("ReadBox", CallArguments.Empty);
            Assert.Equal("abc", ((StringValue)value).Text);
        });
    }

    [Fact]
    public async Task NameInsideForLabelsManyNodesAsASet()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = [1, 2, 3]

            window MainWindow
              Column
                for item in items
                  Button "Row {item}"
                    Name: RowButton
            """);

        IWindowInstance window = harness.WindowInstance();
        Assert.Equal(3, window.Names.Find("RowButton").Count);
        Assert.True(window.Names.IsRepeated("RowButton"));
    }

    [Fact]
    public async Task NameInsideForIsIndexableByKey()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a", "b", "c"]

            window MainWindow
              Column
                for item in items
                  Button "Row {item}"
                    Name: RowButton

            function LabelFor(key) => MainWindow.RowButton.Get(key).Label
            """);

        await harness.OnScheduler(async () =>
        {
            ScriptValue value = await harness.Program.CallFunction("LabelFor", CallArguments.Of(new StringValue("b")));
            Assert.Equal("Row b", ((StringValue)value).Text);
        });
    }

    [Fact]
    public async Task UnknownNodeNameBecomesAnErrorPlaceholderAndReportsAFailure()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Wibble "x"
                Text "after"
            """);

        string outline = await harness.Outline();
        Assert.Contains("Wibble", outline, StringComparison.Ordinal);
        Assert.Contains("after", outline, StringComparison.Ordinal);
        Assert.NotEmpty(harness.Failures);
        Assert.NotEmpty(harness.WindowInstance().Errors);
    }

    [Fact]
    public async Task UnknownPropertyOnAWidgetBecomesAnErrorPlaceholder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Go"
                  Wobble: 3
            """);

        string outline = await harness.Outline();
        Assert.Contains("Wobble", outline, StringComparison.Ordinal);
        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("Wobble", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConstantPropertyIsAppliedOnceWithoutBinding()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Text "static"
                  Color: #ff0000
            """);

        SceneNode text = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Text);
        Assert.Equal(new SceneColor(255, 0, 0, 255), text.Properties.Get("Color", SceneColor.Black));
    }

    [Fact]
    public async Task StateReadingPropertyFollowsTheState()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 0

            window MainWindow
              Column
                Text "Count: {count}"
                  Name: Counter
                Button "Bump" => count += 1
            """);

        Assert.Equal("Count: 0", harness.Text("Counter"));
        await harness.Click("BumpButton");
        Assert.Equal("Count: 1", harness.Text("Counter"));
        await harness.Click("BumpButton");
        await harness.Click("BumpButton");
        Assert.Equal("Count: 3", harness.Text("Counter"));
    }

    [Fact]
    public async Task DerivedValuesAreBindable()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state first = 2
            state second = 3
            derive total = first + second

            window MainWindow
              Column
                Text "Total {total}"
                  Name: Totals
                Button "Bump" => first += 10
            """);

        Assert.Equal("Total 5", harness.Text("Totals"));
        await harness.Click("BumpButton");
        Assert.Equal("Total 15", harness.Text("Totals"));
    }

    [Fact]
    public async Task BindingsOnlyReevaluateWhenTheirDependenciesChange()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state a = 1
            state b = 1
            state evaluations = 0

            function Track(value)
              return value

            window MainWindow
              Column
                Text "A {a}"
                  Name: AText
                Text "B {b}"
                  Name: BText
                Button "Bump a" => a += 1
            """);

        SceneNode bText = harness.Node("BText");
        await harness.Click("BumpAButton");
        Assert.Equal("A 2", harness.Text("AText"));
        Assert.Same(bText, harness.Node("BText"));
        Assert.Equal("B 1", harness.Text("BText"));
    }

    [Fact]
    public async Task StyleLikePropertyBindingUpdatesTheScene()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state wide = false

            window MainWindow
              Column
                Text "x"
                  Name: Target
                  Width: if wide then 200 else 50
                Button "Widen" => wide = true
            """);

        await harness.Outline();
        Assert.Equal(50, harness.Node("Target").Bounds.Width, 1);
        await harness.Click("WidenButton");
        await harness.Outline();
        Assert.Equal(200, harness.Node("Target").Bounds.Width, 1);
    }

    [Fact]
    public async Task VisibleEnabledAndSelectedFollowTheirBindings()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state active = true

            window MainWindow
              Column
                Button "Probe"
                  Visible: active
                  Enabled: active
                  Selected: !active
                Button "Toggle" => active = !active
            """);

        SceneNode probe = harness.Node("ProbeButton");
        Assert.True(probe.Visible);
        Assert.True(probe.Enabled);
        Assert.False(probe.Selected);
        await harness.Click("ToggleButton");
        Assert.False(probe.Visible);
        Assert.False(probe.Enabled);
        Assert.True(probe.Selected);
    }

    [Fact]
    public async Task TooltipFocusableAndTabIndexAreApplied()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Button "Probe"
                  Tooltip: "Helpful"
                  Focusable: false
                  TabIndex: 4
            """);

        SceneNode probe = harness.Node("ProbeButton");
        Assert.Equal("Helpful", probe.Tooltip);
        Assert.False(probe.Focusable);
        Assert.Equal(4, probe.TabIndex);
    }

    [Fact]
    public async Task WindowDragMarksTheNodeAsADragRegion()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Row
                  Name: Handle
                  WindowDrag: true
            """);

        Assert.True(harness.Node("Handle").WindowDrag);
    }

    [Fact]
    public async Task LocalDeclarationsInNodeBodiesAreVisibleToTheirChildren()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state base = 4

            window MainWindow
              Column
                let doubled = 8
                derive tripled = base * 3
                Text "d {doubled} t {tripled}"
                  Name: Shown
                Button "Bump" => base += 1
            """);

        Assert.Equal("d 8 t 12", harness.Text("Shown"));
        await harness.Click("BumpButton");
        Assert.Equal("d 8 t 15", harness.Text("Shown"));
    }

    [Fact]
    public async Task WindowLevelStateAndFunctionsWork()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              state clicks = 0
              function Click() => clicks += 1
              Column
                Text "n {clicks}"
                  Name: Shown
                Button "Go" => Click()
            """);

        await harness.Click("GoButton");
        await harness.Click("GoButton");
        Assert.Equal("n 2", harness.Text("Shown"));
    }

    [Fact]
    public async Task WindowParametersAreBoundFromTheArguments()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor(filePath: String = "none") hidden
              Title: "Editing {filePath}"
              Column
                Text "path {filePath}"
                  Name: Shown

            window MainWindow
              Column
                Button "Open" => Editor.Open("Notes.txt")
            """);

        await harness.Click("OpenButton");
        Assert.Equal(2, harness.Runtime.Windows.Registry.Windows.Count);
        IWindowInstance editor = harness.Runtime.Windows.Registry.Windows[1];
        Assert.Equal("Editing Notes.txt", editor.Title);
        Assert.Equal("path Notes.txt", editor.Names.Find("Shown").First().Text);
    }

    [Fact]
    public async Task MissingRequiredWindowParameterFailsTheOpen()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Editor(filePath: String) hidden
              Column
                Text "x"

            window MainWindow
              Column
                Button "Open" => Editor.Open()
            """);

        await harness.Click("OpenButton");
        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.NotEmpty(harness.Failures);
    }

    [Fact]
    public async Task HiddenWindowIsNotOpenedAtStartup()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window Popup hidden
              Column
                Text "x"

            window MainWindow
              Column
                Text "y"
            """);

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        Assert.Equal("MainWindow", harness.WindowInstance().Definition.Name);
    }

    [Fact]
    public async Task EveryNonHiddenWindowOpensAtStartup()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window First
              Column
                Text "1"

            window Second
              Column
                Text "2"
            """);

        Assert.Equal(["First", "Second"], harness.Runtime.Windows.Registry.Windows.Select(window => window.Definition.Name));
        Assert.Equal(2, harness.Platform.OffscreenWindows.Count);
    }
}
