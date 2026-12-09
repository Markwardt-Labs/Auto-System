namespace Markwardt.ControlScript.Tests;

public sealed class TodoExampleTests
{
    private async Task<UiHarness> Start()
        => await UiHarness.Example("Todo.ctrl");

    private IEnumerable<string> Rows(UiHarness harness)
        => harness.WindowInstance().Root.Descendants().Where(node => node.Kind == SceneWidgetKind.Text && node.Parent?.Kind == SceneWidgetKind.Row && node.Parent.Children.Any(child => child.Kind == SceneWidgetKind.CheckBox)).Select(node => node.Text ?? string.Empty);

    [Fact]
    public async Task StartsEmptyWithZeroLeft()
    {
        await using UiHarness harness = await Start();

        Assert.Equal("Todos (0 left)", harness.Window().Title);
        Assert.Empty(Rows(harness));
    }

    [Fact]
    public async Task ClickingAddAddsAnItemAndClearsTheDraft()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "Buy milk");
        await harness.Click("AddButton");

        Assert.Equal(["Buy milk"], Rows(harness));
        Assert.Equal(string.Empty, ((StringValue)harness.State("draft")).Text);
        Assert.Equal(string.Empty, harness.Node("DraftInput").Properties.Get("Value", "x"));
        Assert.Equal("Todos (1 left)", harness.Window().Title);
    }

    [Fact]
    public async Task EnterInTheInputAddsAnItem()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "Walk dog");
        await harness.Press(Key.Enter);

        Assert.Equal(["Walk dog"], Rows(harness));
    }

    [Fact]
    public async Task BlankDraftsAreIgnored()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "   ");
        await harness.Click("AddButton");

        Assert.Empty(Rows(harness));
    }

    [Fact]
    public async Task ItemsKeepTheirNodesWhenOthersAreAdded()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "first");
        await harness.Click("AddButton");
        SceneNode first = harness.WindowInstance().Root.Descendants().First(node => node.Text == "first");
        await harness.Type("DraftInput", "second");
        await harness.Click("AddButton");

        Assert.Same(first, harness.WindowInstance().Root.Descendants().First(node => node.Text == "first"));
        Assert.Equal(["first", "second"], Rows(harness));
    }

    [Fact]
    public async Task CheckingAnItemUpdatesTheRemainingCountAndEnablesClear()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "a");
        await harness.Click("AddButton");
        await harness.Type("DraftInput", "b");
        await harness.Click("AddButton");
        Assert.False(harness.Node("ClearDoneButton").Enabled);
        await harness.Click("Window/Column[0]/ScrollView[1]/Column[0]/Row[0]/CheckBox[0]");

        Assert.Equal("Todos (1 left)", harness.Window().Title);
        Assert.True(harness.Node("ClearDoneButton").Enabled);
    }

    [Fact]
    public async Task ClearDoneRemovesOnlyFinishedItems()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "a");
        await harness.Click("AddButton");
        await harness.Type("DraftInput", "b");
        await harness.Click("AddButton");
        await harness.Click("Window/Column[0]/ScrollView[1]/Column[0]/Row[0]/CheckBox[0]");
        await harness.Click("ClearDoneButton");

        Assert.Equal(["b"], Rows(harness));
    }

    [Fact]
    public async Task DoneItemsAreStruckThrough()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "a");
        await harness.Click("AddButton");
        await harness.Click("Window/Column[0]/ScrollView[1]/Column[0]/Row[0]/CheckBox[0]");
        await harness.Outline();

        SceneNode text = harness.WindowInstance().Root.Descendants().First(node => node.Text == "a");
        Assert.Equal(SceneTextDecoration.Strikethrough, text.Computed.TextDecoration);
    }

    [Fact]
    public async Task StatesAreRecordsWithKeysSoRowsAreMatchedById()
    {
        await using UiHarness harness = await Start();

        await harness.Type("DraftInput", "a");
        await harness.Click("AddButton");
        await harness.Type("DraftInput", "b");
        await harness.Click("AddButton");

        Assert.Equal(2, ((ListValue)harness.State("todos")).Count);
        Assert.Equal(3, ((IntegerValue)harness.State("nextIdentifier")).Value);
    }

    [Fact]
    [Trait("Category", "Slow")]
    public async Task ManyItemsBuildQuickly()
    {
        await using UiHarness harness = await Start();

        for (int index = 0; index < 25; index++)
        {
            await harness.Type("DraftInput", "item " + index);
            await harness.Click("AddButton");
        }

        Assert.Equal(25, Rows(harness).Count());
        Assert.Equal("Todos (25 left)", harness.Window().Title);
    }
}
