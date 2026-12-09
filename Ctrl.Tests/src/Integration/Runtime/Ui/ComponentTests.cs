namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ComponentTests
{
    [Fact]
    public async Task ComponentExpandsToItsBody()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Card(title: String)
              Column
                Text title

            window MainWindow
              Column
                Name: Box
                Card("Hello")
            """);

        SceneNode card = harness.Node("Box").Children[0];
        Assert.Equal(SceneWidgetKind.Column, card.Kind);
        Assert.Equal("Hello", card.Children[0].Text);
        Assert.Equal("Card", card.ComponentName);
    }

    [Fact]
    public async Task FirstParameterIsThePrimaryArgument()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Card(title: String)
              Text title

            window MainWindow
              Column
                Name: Box
                Card "Account"
            """);

        Assert.Equal("Account", harness.Node("Box").Children[0].Text);
    }

    [Fact]
    public async Task NamedAndDefaultedParametersAreBound()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Card(title: String, subtitle = "none")
              Column
                Text title
                Text subtitle

            window MainWindow
              Column
                Name: Box
                Card("One", subtitle: "Sub")
                Card("Two")
            """);

        SceneNode one = harness.Node("Box").Children[0];
        SceneNode two = harness.Node("Box").Children[1];
        Assert.Equal(["One", "Sub"], [.. one.Children.Select(child => child.Text ?? string.Empty)]);
        Assert.Equal(["Two", "none"], [.. two.Children.Select(child => child.Text ?? string.Empty)]);
    }

    [Fact]
    public async Task MissingRequiredComponentArgumentShowsAnErrorPlaceholder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Card(title: String)
              Text title

            window MainWindow
              Column
                Name: Box
                Card()
                Text "after"
            """);

        Assert.Equal("after", harness.Node("Box").Children[^1].Text);
        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("title", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ComponentParametersAreReactive()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Label(text: String)
              Text "[{text}]"

            state name = "a"

            window MainWindow
              Column
                Name: Box
                Label(name)
                Button "Change" => name = "b"
            """);

        SceneNode label = harness.Node("Box").Children[0];
        Assert.Equal("[a]", label.Text);
        await harness.Click("ChangeButton");
        Assert.Same(label, harness.Node("Box").Children[0]);
        Assert.Equal("[b]", label.Text);
    }

    [Fact]
    public async Task SlotReceivesTheCallersChildren()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Panel(title: String)
              Column
                Text title
                slot

            window MainWindow
              Column
                Name: Box
                Panel("Disks")
                  Text "first"
                  Text "second"
            """);

        SceneNode panel = harness.Node("Box").Children[0];
        Assert.Equal(["Disks", "first", "second"], [.. panel.Children.Select(child => child.Text ?? string.Empty)]);
    }

    [Fact]
    public async Task SlotContentSeesTheCallersScope()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Panel(title: String)
              Column
                Text title
                slot

            state greeting = "hello"

            window MainWindow
              Column
                Name: Box
                Panel("P")
                  Text "{greeting}"
                Button "Change" => greeting = "bye"
            """);

        SceneNode panel = harness.Node("Box").Children[0];
        Assert.Equal("hello", panel.Children[1].Text);
        await harness.Click("ChangeButton");
        Assert.Equal("bye", panel.Children[1].Text);
    }

    [Fact]
    public async Task SlotCanSitBetweenOtherNodes()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Frame()
              Column
                Text "top"
                slot
                Text "bottom"

            window MainWindow
              Column
                Name: Box
                Frame()
                  Text "middle"
            """);

        SceneNode frame = harness.Node("Box").Children[0];
        Assert.Equal(["top", "middle", "bottom"], [.. frame.Children.Select(child => child.Text ?? string.Empty)]);
    }

    [Fact]
    public async Task SlotAcceptsControlFlow()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Panel()
              Column
                slot

            state items = ["a", "b"]

            window MainWindow
              Column
                Name: Box
                Panel()
                  for item in items
                    Text item
                Button "More" => items.Add("c")
            """);

        SceneNode panel = harness.Node("Box").Children[0];
        Assert.Equal(2, panel.Children.Count);
        await harness.Click("MoreButton");
        Assert.Equal(["a", "b", "c"], [.. panel.Children.Select(child => child.Text ?? string.Empty)]);
    }

    [Fact]
    public async Task PropertyLinesApplyToTheComponentRoot()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Card(title: String)
              Column
                Text title

            window MainWindow
              Column
                Name: Box
                Card("Hi")
                  Width: 300
            """);

        await harness.Outline();
        Assert.Equal(300, harness.Node("Box").Children[0].Bounds.Width, 1);
    }

    [Fact]
    public async Task PropertyLinesOnAMultiRootComponentShowAnError()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Pair()
              Text "one"
              Text "two"

            window MainWindow
              Column
                Name: Box
                Pair()
                  Width: 300
            """);

        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("does not have a single root", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ComponentWithSeveralRootsAddsAllOfThem()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Pair()
              Text "one"
              Text "two"

            window MainWindow
              Column
                Name: Box
                Pair()
            """);

        Assert.Equal(["one", "two"], [.. harness.Node("Box").Children.Select(child => child.Text ?? string.Empty)]);
    }

    [Fact]
    public async Task EachComponentInstanceHasItsOwnState()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Counter()
              state count = 0
              Row
                Button "+" => count += 1
                Text "{count}"

            window MainWindow
              Column
                Name: Box
                Counter()
                Counter()
            """);

        SceneNode first = harness.Node("Box").Children[0];
        SceneNode second = harness.Node("Box").Children[1];
        await harness.Input(UiInputKind.Click, "Window/Column[0]/Row[0]/Button[0]");
        Assert.Equal("1", first.Children[1].Text);
        Assert.Equal("0", second.Children[1].Text);
        await harness.Input(UiInputKind.Click, "Window/Column[0]/Row[1]/Button[0]");
        await harness.Input(UiInputKind.Click, "Window/Column[0]/Row[1]/Button[0]");
        Assert.Equal("1", first.Children[1].Text);
        Assert.Equal("2", second.Children[1].Text);
    }

    [Fact]
    public async Task KeyedComponentInstancesKeepTheirStateWhenReordered()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Row2(label: String)
              state clicks = 0
              Row
                Button "go" => clicks += 1
                Text "{label}:{clicks}"

            state names = ["a", "b"]

            window MainWindow
              shortcut Key.R with ModifierKey.Control => names = names.Reversed()
              Column
                Name: Box
                for name in names key name
                  Row2(name)
            """);

        await harness.Input(UiInputKind.Click, "Window/Column[0]/Row[0]/Button[0]");
        Assert.Equal("a:1", harness.Node("Box").Children[0].Children[1].Text);
        await harness.Press(Key.R, ModifierKey.Control);
        Assert.Equal("b:0", harness.Node("Box").Children[0].Children[1].Text);
        Assert.Equal("a:1", harness.Node("Box").Children[1].Children[1].Text);
    }

    [Fact]
    public async Task FunctionParametersReportEventsToTheCaller()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Pusher(onPush: Function)
              Button "Push" => onPush()

            state pushes = 0

            function Bump() => pushes += 1

            window MainWindow
              Column
                Pusher(Bump)
                Text "p {pushes}"
                  Name: Shown
            """);

        await harness.Click("PushButton");
        await harness.Click("PushButton");
        Assert.Equal("p 2", harness.Text("Shown"));
    }

    [Fact]
    public async Task NamedNodesInsideAComponentArePrivateToIt()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Form()
              Column
                Input
                  Name: Secret

            window MainWindow
              Column
                Form()
                Input
                  Name: Visible
            """);

        IWindowInstance window = harness.WindowInstance();
        Assert.Empty(window.Names.Find("Secret"));
        Assert.Single(window.Names.Find("Visible"));
    }

    [Fact]
    public async Task ComponentCanUseOtherComponents()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Inner(text: String)
              Text text

            component Outer(text: String)
              Column
                Inner(text)
                Inner("{text}!")

            window MainWindow
              Column
                Name: Box
                Outer("x")
            """);

        SceneNode outer = harness.Node("Box").Children[0];
        Assert.Equal(["x", "x!"], [.. outer.Children.Select(child => child.Text ?? string.Empty)]);
    }

    [Fact]
    public async Task ComponentTypeStyleDeclaredInItsBodyAppliesInsideIt()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Bar()
              style for Button
                Background: #112233
              Column
                Button "In"

            window MainWindow
              Column
                Name: Box
                Bar()
                Button "Out"
            """);

        await harness.Outline();
        SceneNode inside = harness.Node("Box").Children[0].Children[0];
        SceneNode outside = harness.Node("Box").Children[1];
        Assert.Equal(new SceneColor(0x11, 0x22, 0x33, 255), inside.Computed.BackgroundColor);
        Assert.NotEqual(new SceneColor(0x11, 0x22, 0x33, 255), outside.Computed.BackgroundColor);
    }

    [Fact]
    public async Task ComponentCanDeclareFunctionsAndDerivedValues()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Stepper(start: Integer)
              state value = start
              derive doubled = value * 2
              function Step() => value += 1
              Row
                Button "Step" => Step()
                Text "{doubled}"

            window MainWindow
              Column
                Name: Box
                Stepper(5)
            """);

        SceneNode stepper = harness.Node("Box").Children[0];
        Assert.Equal("10", stepper.Children[1].Text);
        await harness.Click("StepButton");
        Assert.Equal("12", stepper.Children[1].Text);
    }

    [Fact]
    public async Task ComponentIfBlocksRespondToParameters()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Card(title: String, subtitle = null)
              Column
                Text title
                if subtitle != null
                  Text subtitle

            state sub = null

            window MainWindow
              Column
                Name: Box
                Card("T", subtitle: sub)
                Button "Set" => sub = "S"
            """);

        SceneNode card = harness.Node("Box").Children[0];
        Assert.Single(card.Children);
        await harness.Click("SetButton");
        Assert.Equal(["T", "S"], [.. card.Children.Select(child => child.Text ?? string.Empty)]);
    }
}
