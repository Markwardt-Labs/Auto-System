namespace Markwardt.ControlScript.Tests;

public sealed class NodeGuardTests
{
    public NodeGuardTests()
    {
        window.SetupGet(mock => mock.Updates).Returns(updates);
        guard = new NodeGuard("k", new BuildLifetime(window.Object), updates);
        guard.Attach(new StaticSegment([real]));
    }

    private readonly Mock<IWindowInstance> window = new();
    private readonly SceneUpdateQueue updates = new();
    private readonly SceneNode real = new("k", SceneWidgetKind.Text) { Text = "real" };
    private readonly NodeGuard guard;

    private SourceSpan Span(int line)
        => new() { File = "/a.ctrl", Start = new SourceLocation { Line = line, Column = 5, Offset = 0 }, End = new SourceLocation { Line = line, Column = 9, Offset = 4 } };

    [Fact]
    public void ShowsTheBuiltNodesWhileNothingFailed()
    {
        Assert.False(guard.IsFailed);
        Assert.Same(real, Assert.Single(guard.Nodes));
    }

    [Fact]
    public void ShowsAPlaceholderWithMessageAndLocationAfterAFailure()
    {
        object source = new();

        guard.Fail(source, "Text.Text: bad", Span(7));

        Assert.True(guard.IsFailed);
        SceneNode placeholder = Assert.Single(guard.Nodes);
        Assert.NotSame(real, placeholder);
        Assert.Equal("k", placeholder.Key);
        Assert.Equal("Error", placeholder.Name);
        Assert.Equal("! Text.Text: bad (/a.ctrl:7:5)", placeholder.Text);
    }

    [Fact]
    public void BringsTheBuiltNodesBackWhenTheLastFailureRecovers()
    {
        object source = new();
        guard.Fail(source, "x", Span(1));

        guard.Recover(source);

        Assert.False(guard.IsFailed);
        Assert.Same(real, Assert.Single(guard.Nodes));
    }

    [Fact]
    public void StaysAPlaceholderWhileAnotherSourceStillFails()
    {
        object first = new();
        object second = new();
        guard.Fail(first, "one", Span(1));
        guard.Fail(second, "two", Span(2));

        guard.Recover(first);

        Assert.True(guard.IsFailed);
        Assert.Contains("two", Assert.Single(guard.Nodes).Text, StringComparison.Ordinal);
        guard.Recover(second);
        Assert.Same(real, Assert.Single(guard.Nodes));
    }

    [Fact]
    public void MentionsTheNumberOfFurtherFailures()
    {
        guard.Fail(new object(), "one", Span(1));
        guard.Fail(new object(), "two", Span(2));

        Assert.Contains("(and 1 more)", Assert.Single(guard.Nodes).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void RecoveringASourceThatNeverFailedChangesNothingAndDoesNotAnnounce()
    {
        int changes = 0;
        guard.Changed = () => changes++;

        guard.Recover(new object());

        Assert.Equal(0, changes);
        Assert.Same(real, Assert.Single(guard.Nodes));
    }

    [Fact]
    public void AnnouncesEveryChangeOfTheNodes()
    {
        int changes = 0;
        guard.Changed = () => changes++;
        object source = new();

        guard.Fail(source, "x", Span(1));
        guard.Recover(source);

        Assert.Equal(2, changes);
    }

    [Fact]
    public void ForwardsChangesOfTheInnerSegment()
    {
        int changes = 0;
        SwitchSegment inner = new(window.Object, new BuildLifetime(window.Object));
        NodeGuard other = new("k", new BuildLifetime(window.Object), updates);
        other.Attach(inner);
        other.Changed = () => changes++;

        inner.Show(0, null);

        Assert.Equal(1, changes);
    }

    [Fact]
    public void AGuardThatFailedBeforeAnythingWasAttachedShowsThePlaceholder()
    {
        NodeGuard early = new("e", new BuildLifetime(window.Object), updates);

        early.Fail(early, "no such widget", Span(3));

        Assert.Contains("no such widget", Assert.Single(early.Nodes).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AGuardWithoutAnInnerSegmentAndNoFailureHasNoNodes()
        => Assert.Empty(new NodeGuard("e", new BuildLifetime(window.Object), updates).Nodes);
}
