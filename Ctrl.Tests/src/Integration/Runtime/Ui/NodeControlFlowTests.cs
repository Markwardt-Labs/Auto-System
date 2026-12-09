namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class NodeControlFlowTests
{
    private string[] Texts(UiHarness harness, string container)
        => [.. harness.Node(container).Children.Select(child => child.Text ?? string.Empty)];

    [Fact]
    public async Task IfShowsItsBranchAndFollowsTheCondition()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state loading = true

            window MainWindow
              Column
                Name: Box
                if loading
                  Text "Loading"
                else
                  Text "Done"
                Button "Finish" => loading = false
            """);

        Assert.Equal("Loading", harness.Node("Box").Children[0].Text);
        await harness.Click("FinishButton");
        Assert.Equal("Done", harness.Node("Box").Children[0].Text);
        Assert.Equal(2, harness.Node("Box").Children.Count);
    }

    [Fact]
    public async Task IfWithoutElseRemovesTheNodesWhenFalse()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state shown = true

            window MainWindow
              Column
                Name: Box
                if shown
                  Text "Visible"
                Button "Hide" => shown = false
            """);

        Assert.Equal(2, harness.Node("Box").Children.Count);
        await harness.Click("HideButton");
        Assert.Single(harness.Node("Box").Children);
        Assert.Equal(SceneWidgetKind.Button, harness.Node("Box").Children[0].Kind);
    }

    [Fact]
    public async Task ElseIfChainPicksTheFirstTrueBranch()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state level = 0

            window MainWindow
              Column
                Name: Box
                if level == 0
                  Text "zero"
                else if level == 1
                  Text "one"
                else
                  Text "many"
                Button "Up" => level += 1
            """);

        Assert.Equal("zero", harness.Node("Box").Children[0].Text);
        await harness.Click("UpButton");
        Assert.Equal("one", harness.Node("Box").Children[0].Text);
        await harness.Click("UpButton");
        Assert.Equal("many", harness.Node("Box").Children[0].Text);
    }

    [Fact]
    public async Task IfKeepsNodeIdentityWhileTheBranchStaysTheSame()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 2

            window MainWindow
              Column
                Name: Box
                if count > 1
                  Text "big {count}"
                Button "Up" => count += 1
            """);

        SceneNode before = harness.Node("Box").Children[0];
        await harness.Click("UpButton");
        Assert.Same(before, harness.Node("Box").Children[0]);
        Assert.Equal("big 3", before.Text);
    }

    [Fact]
    public async Task IfRebuildsTheBranchWhenItComesBack()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state shown = true

            window MainWindow
              Column
                Name: Box
                if shown
                  Text "x"
                Button "Toggle" => shown = !shown
            """);

        SceneNode first = harness.Node("Box").Children[0];
        await harness.Click("ToggleButton");
        await harness.Click("ToggleButton");
        Assert.NotSame(first, harness.Node("Box").Children[0]);
        Assert.Equal("x", harness.Node("Box").Children[0].Text);
    }

    [Fact]
    public async Task IfBranchBindingsStopWhenTheBranchIsRemoved()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state shown = true
            state count = 0

            window MainWindow
              Column
                Name: Box
                if shown
                  Text "c {count}"
                Button "Hide" => shown = false
                Button "Bump" => count += 1
            """);

        SceneNode text = harness.Node("Box").Children[0];
        await harness.Click("HideButton");
        await harness.Click("BumpButton");
        Assert.Equal("c 0", text.Text);
    }

    [Fact]
    public async Task IfBranchCanDeclareLocals()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state shown = true
            state base = 3

            window MainWindow
              Column
                Name: Box
                if shown
                  derive twice = base * 2
                  Text "twice {twice}"
                Button "Bump" => base += 1
            """);

        Assert.Equal("twice 6", harness.Node("Box").Children[0].Text);
        await harness.Click("BumpButton");
        Assert.Equal("twice 8", harness.Node("Box").Children[0].Text);
    }

    [Fact]
    public async Task ForBuildsOneNodePerItem()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a", "b", "c"]

            window MainWindow
              Column
                Name: Box
                for item in items
                  Text item
            """);

        Assert.Equal(["a", "b", "c"], Texts(harness, "Box"));
    }

    [Fact]
    public async Task ForOfAnEmptyListBuildsNothing()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items: List<String> = []

            window MainWindow
              Column
                Name: Box
                for item in items
                  Text item
            """);

        Assert.Empty(harness.Node("Box").Children);
    }

    [Fact]
    public async Task ForAddsAndRemovesItemsAsTheListChanges()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a", "b"]

            window MainWindow
              Column
                Name: Box
                for item in items key item
                  Text item
                Button "Add" => items.Add("c")
                Button "Drop" => items = items.Where(_ != "a")
            """);

        Assert.Equal(["a", "b", "Add", "Drop"], Texts(harness, "Box"));
        await harness.Click("AddButton");
        Assert.Equal(["a", "b", "c", "Add", "Drop"], Texts(harness, "Box"));
        await harness.Click("DropButton");
        Assert.Equal(["b", "c", "Add", "Drop"], Texts(harness, "Box"));
    }

    [Fact]
    public async Task KeyedForKeepsNodeIdentityAcrossReordering()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a", "b", "c"]

            window MainWindow
              Column
                Name: Box
                for item in items key item
                  Text item
                Button "Reverse" => items = items.Reversed()
            """);

        SceneNode a = harness.Node("Box").Children[0];
        SceneNode b = harness.Node("Box").Children[1];
        SceneNode c = harness.Node("Box").Children[2];
        await harness.Click("ReverseButton");
        Assert.Same(c, harness.Node("Box").Children[0]);
        Assert.Same(b, harness.Node("Box").Children[1]);
        Assert.Same(a, harness.Node("Box").Children[2]);
    }

    [Fact]
    public async Task KeyedForKeepsExistingNodesWhenItemsAreInsertedBeforeThem()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["b", "c"]

            window MainWindow
              Column
                Name: Box
                for item in items key item
                  Text item
                Button "Prepend" => items = ["a", ...items]
            """);

        SceneNode b = harness.Node("Box").Children[0];
        SceneNode c = harness.Node("Box").Children[1];
        await harness.Click("PrependButton");
        Assert.Equal(["a", "b", "c", "Prepend"], Texts(harness, "Box"));
        Assert.Same(b, harness.Node("Box").Children[1]);
        Assert.Same(c, harness.Node("Box").Children[2]);
    }

    [Fact]
    public async Task ForWithoutKeyMatchesByPosition()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = [[1], [2], [3]]

            window MainWindow
              Column
                Name: Box
                for item in items
                  Text "n {item[0]}"
                Button "Reverse" => items = items.Reversed()
            """);

        SceneNode first = harness.Node("Box").Children[0];
        await harness.Click("ReverseButton");
        Assert.Same(first, harness.Node("Box").Children[0]);
        Assert.Equal("n 3", first.Text);
    }

    [Fact]
    public async Task ForUsesTheRecordKeyFieldWithoutAKeyClause()
    {
        await using UiHarness harness = await UiHarness.Script("""
            record Entry
              Identifier: Integer key
              Label: String

            state entries = [Entry(Identifier: 1, Label: "one"), Entry(Identifier: 2, Label: "two")]

            window MainWindow
              Column
                Name: Box
                for entry in entries
                  Text entry.Label
                Button "Swap" => entries = entries.Reversed()
            """);

        SceneNode one = harness.Node("Box").Children[0];
        SceneNode two = harness.Node("Box").Children[1];
        await harness.Click("SwapButton");
        Assert.Same(two, harness.Node("Box").Children[0]);
        Assert.Same(one, harness.Node("Box").Children[1]);
    }

    [Fact]
    public async Task ForUsesAnExplicitKeyExpression()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = [Map(id: 1, label: "one"), Map(id: 2, label: "two")]

            window MainWindow
              Column
                Name: Box
                for item in items key item.id
                  Text item.label
                Button "Swap" => items = items.Reversed()
            """);

        SceneNode one = harness.Node("Box").Children[0];
        await harness.Click("SwapButton");
        Assert.Same(one, harness.Node("Box").Children[1]);
        Assert.Equal("one", one.Text);
    }

    [Fact]
    public async Task ForItemValuesUpdateWhenAnItemChangesButKeepsItsKey()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = [Map(id: 1, label: "one")]

            window MainWindow
              Column
                Name: Box
                for item in items key item.id
                  Text item.label
                Button "Rename" => items = [Map(id: 1, label: "uno")]
            """);

        SceneNode text = harness.Node("Box").Children[0];
        await harness.Click("RenameButton");
        Assert.Same(text, harness.Node("Box").Children[0]);
        Assert.Equal("uno", text.Text);
    }

    [Fact]
    public async Task ForOverEnumerationMembersUsesTheMembersAsKeys()
    {
        await using UiHarness harness = await UiHarness.Script("""
            enumeration Mode
              Fast
              Slow

            state modes = [Mode.Fast, Mode.Slow]

            window MainWindow
              Column
                Name: Box
                for mode in modes
                  Text "{mode}"
                Button "Reverse" => modes = modes.Reversed()
            """);

        SceneNode fast = harness.Node("Box").Children[0];
        await harness.Click("ReverseButton");
        Assert.Same(fast, harness.Node("Box").Children[1]);
    }

    [Fact]
    public async Task ForWithDuplicateKeysStillBuildsEveryItem()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["x", "x", "x"]

            window MainWindow
              Column
                Name: Box
                for item in items key item
                  Text item
            """);

        Assert.Equal(["x", "x", "x"], Texts(harness, "Box"));
    }

    [Fact]
    public async Task ForOverARangeWorks()
    {
        await using UiHarness harness = await UiHarness.Script("""
            window MainWindow
              Column
                Name: Box
                for index in 0..3
                  Text "row {index}"
            """);

        Assert.Equal(["row 0", "row 1", "row 2"], Texts(harness, "Box"));
    }

    [Fact]
    public async Task ForDestructuresMapEntries()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state settings = Map(alpha: 1, beta: 2)

            window MainWindow
              Column
                Name: Box
                for [name, value] in settings key name
                  Text "{name}={value}"
            """);

        Assert.Equal(["alpha=1", "beta=2"], Texts(harness, "Box"));
    }

    [Fact]
    public async Task NestedForLoopsBuildTheProduct()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state rows = [1, 2]
            state columns = ["a", "b"]

            window MainWindow
              Column
                Name: Box
                for row in rows
                  Row
                    for column in columns
                      Text "{row}{column}"
            """);

        Assert.Equal(2, harness.Node("Box").Children.Count);
        Assert.Equal(["1a", "1b"], [.. harness.Node("Box").Children[0].Children.Select(child => child.Text ?? string.Empty)]);
        Assert.Equal(["2a", "2b"], [.. harness.Node("Box").Children[1].Children.Select(child => child.Text ?? string.Empty)]);
    }

    [Fact]
    public async Task ForInsideIfFollowsBoth()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state shown = true
            state items = [1, 2]

            window MainWindow
              Column
                Name: Box
                if shown
                  for item in items
                    Text "i{item}"
                Button "Hide" => shown = false
                Button "More" => items.Add(3)
            """);

        Assert.Equal(["i1", "i2", "Hide", "More"], Texts(harness, "Box"));
        await harness.Click("MoreButton");
        Assert.Equal(["i1", "i2", "i3", "Hide", "More"], Texts(harness, "Box"));
        await harness.Click("HideButton");
        Assert.Equal(["Hide", "More"], Texts(harness, "Box"));
    }

    [Fact]
    public async Task ForItemsKeepFocusWhenTheListReorders()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = ["a", "b", "c"]

            window MainWindow
              shortcut Key.R with ModifierKey.Control => items = items.Reversed()
              Column
                Name: Box
                for item in items key item
                  Input
                    Placeholder: item
            """);

        SceneNode second = harness.Node("Box").Children[1];
        await harness.Input(UiInputKind.Focus, "Window/Column[0]/Input[1]");
        Assert.True(second.Focused);
        await harness.Press(Key.R, ModifierKey.Control);
        Assert.True(second.Focused);
        Assert.Same(second, harness.Windows.Views[0].Controller.Focused);
    }

    [Fact]
    public async Task ForItemsKeepTheirScrollOffsetWhenTheListChanges()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state items = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20]

            window MainWindow
              Column
                ScrollView
                  Name: Scroller
                  Height: 100
                  Column
                    for item in items key item
                      Text "line {item}"
                Button "Append" => items.Add(21)
            """);

        await harness.Input(UiInputKind.Scroll, "Scroller");
        SceneNode scroller = harness.Node("Scroller");
        scroller.ScrollY = 40;
        await harness.Click("AppendButton");
        Assert.Same(scroller, harness.Node("Scroller"));
        Assert.Equal(40, scroller.ScrollY, 3);
    }

    [Fact]
    public async Task MatchPicksTheArmForTheSubject()
    {
        await using UiHarness harness = await UiHarness.Script("""
            enumeration Page
              List
              Grid

            state page = Page.List

            window MainWindow
              Column
                Name: Box
                match page
                  Page.List => Text "list page"
                  Page.Grid => Text "grid page"
                Button "Switch" => page = Page.Grid
            """);

        Assert.Equal("list page", harness.Node("Box").Children[0].Text);
        await harness.Click("SwitchButton");
        Assert.Equal("grid page", harness.Node("Box").Children[0].Text);
    }

    [Fact]
    public async Task MatchArmWithABlockBuildsItsNodeWithBody()
    {
        await using UiHarness harness = await UiHarness.Script("""
            enumeration Page
              List
              Grid

            state page = Page.Grid

            window MainWindow
              Column
                Name: Box
                match page
                  Page.List => Text "list"
                  Page.Grid =>
                    Text "grid"
                      Color: #00ff00
            """);

        SceneNode grid = harness.Node("Box").Children[0];
        Assert.Equal("grid", grid.Text);
        Assert.Equal(new SceneColor(0, 255, 0, 255), grid.Properties.Get("Color", SceneColor.Black));
    }

    [Fact]
    public async Task MatchBindsPatternVariablesForTheArm()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state value = 7

            window MainWindow
              Column
                Name: Box
                match value
                  0 => Text "zero"
                  other => Text "got {other}"
                Button "Bump" => value += 1
            """);

        Assert.Equal("got 7", harness.Node("Box").Children[0].Text);
        await harness.Click("BumpButton");
        Assert.Equal("got 8", harness.Node("Box").Children[0].Text);
    }

    [Fact]
    public async Task MatchWithoutAMatchingArmReportsAMatchError()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state value = 3

            window MainWindow
              Column
                Name: Box
                match value
                  1 => Text "one"
                Button "Bump" => value += 1
            """);

        Assert.NotEmpty(harness.Failures);
    }

    [Fact]
    public async Task StructuralNodesNeedNoStaticSiblingsToStayInOrder()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state first = true
            state second = true

            window MainWindow
              Column
                Name: Box
                if first
                  Text "one"
                Text "middle"
                if second
                  Text "two"
                Button "Toggle first" => first = !first
                Button "Toggle second" => second = !second
            """);

        Assert.Equal(["one", "middle", "two", "Toggle first", "Toggle second"], Texts(harness, "Box"));
        await harness.Click("ToggleFirstButton");
        Assert.Equal(["middle", "two", "Toggle first", "Toggle second"], Texts(harness, "Box"));
        await harness.Click("ToggleFirstButton");
        Assert.Equal(["one", "middle", "two", "Toggle first", "Toggle second"], Texts(harness, "Box"));
        await harness.Click("ToggleSecondButton");
        Assert.Equal(["one", "middle", "Toggle first", "Toggle second"], Texts(harness, "Box"));
    }
}
