namespace Markwardt.ControlScript.Tests;

public sealed class CounterExampleTests
{
    [Fact]
    public async Task CounterShowsItsWindowAndCountsClicks()
    {
        await using UiHarness harness = await UiHarness.Example("Counter.ctrl");

        string before = await harness.Outline();
        Assert.StartsWith("window MainWindow \"Counter\" 280x160", before, StringComparison.Ordinal);
        Assert.Contains("\"Count: 0\"", before, StringComparison.Ordinal);
        Assert.Contains("Button PlusButton \"+\"", before, StringComparison.Ordinal);

        await harness.Click("PlusButton");
        await harness.Click("PlusButton");
        await harness.Click("MinusButton");

        string after = await harness.Outline();
        Assert.Contains("\"Count: 1\"", after, StringComparison.Ordinal);
        Assert.Equal(1, ((IntegerValue)harness.State("count")).Value);
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task ResetReturnsToZero()
    {
        await using UiHarness harness = await UiHarness.Example("Counter.ctrl");

        await harness.Click("PlusButton");
        await harness.Click("PlusButton");
        await harness.Click("ResetButton");

        Assert.Contains("\"Count: 0\"", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CountCanGoNegative()
    {
        await using UiHarness harness = await UiHarness.Example("Counter.ctrl");

        await harness.Click("MinusButton");
        await harness.Click("MinusButton");

        Assert.Contains("\"Count: -2\"", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CounterUpdatesTheSameTextNodeInPlace()
    {
        await using UiHarness harness = await UiHarness.Example("Counter.ctrl");

        SceneNode text = harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Text);
        await harness.Click("PlusButton");
        Assert.Same(text, harness.WindowInstance().Root.Descendants().First(node => node.Kind == SceneWidgetKind.Text));
        Assert.Equal("Count: 1", text.Text);
    }

    [Fact]
    public async Task CounterRendersAndTheScreenshotChangesWhenTheCountChanges()
    {
        await using UiHarness harness = await UiHarness.Example("Counter.ctrl");

        ReadOnlyMemory<byte> before = await harness.Screenshot();
        await harness.Click("PlusButton");
        ReadOnlyMemory<byte> after = await harness.Screenshot();
        Assert.False(before.Span.SequenceEqual(after.Span));
    }

    [Fact]
    public async Task CounterWindowHasTheDeclaredSize()
    {
        await using UiHarness harness = await UiHarness.Example("Counter.ctrl");

        Assert.Equal(280, harness.Window().Width);
        Assert.Equal(160, harness.Window().Height);
        Assert.Equal("Counter", harness.Window().Title);
    }
}
