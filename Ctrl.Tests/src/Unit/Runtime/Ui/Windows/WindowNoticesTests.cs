namespace Markwardt.ControlScript.Tests;

public sealed class WindowNoticesTests
{
    public WindowNoticesTests()
    {
        window.SetupGet(mock => mock.Updates).Returns(updates);
        window.SetupGet(mock => mock.Scope).Returns(new Mock<IScriptScope>().Object);
        window.Setup(mock => mock.Register(It.IsAny<NodeBehavior>())).Callback<NodeBehavior>(behavior => behaviors.Add(behavior));
        notices = new WindowNotices(window.Object);
    }

    private readonly Mock<IWindowInstance> window = new();
    private readonly SceneUpdateQueue updates = new();
    private readonly List<NodeBehavior> behaviors = [];
    private readonly WindowNotices notices;

    [Fact]
    public void NoNoticeAtFirstAndTheSegmentIsEmpty()
    {
        Assert.Empty(notices.Active);
        Assert.Empty(notices.Segment.Nodes);
        Assert.Empty(notices.Bar.Children);
    }

    [Fact]
    public void ShowAddsARowWithTheMessageAndADismissButtonAndPutsTheBarIntoTheSegment()
    {
        notices.Show("Click on Save", "disk full");

        UiNotice notice = Assert.Single(notices.Active);
        Assert.Equal("Click on Save", notice.Source);
        Assert.Equal("disk full", notice.Message);
        Assert.Equal(1, notice.Count);
        SceneNode row = Assert.Single(notices.Bar.Children);
        Assert.Contains("disk full", row.Children[0].Text, StringComparison.Ordinal);
        Assert.Contains("Click on Save", row.Children[0].Text, StringComparison.Ordinal);
        Assert.Equal(SceneWidgetKind.Button, row.Children[1].Kind);
        Assert.Equal("DismissNotice", row.Children[1].Name);
        Assert.Same(notices.Bar, Assert.Single(notices.Segment.Nodes));
    }

    [Fact]
    public void SameFailureAgainRaisesTheCountInsteadOfAddingARow()
    {
        notices.Show("a", "m");
        notices.Show("a", "m");
        notices.Show("a", "m");

        Assert.Equal(3, Assert.Single(notices.Active).Count);
        Assert.Contains("x3", Assert.Single(notices.Bar.Children).Children[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void DifferentMessageOrSourceAddsAnotherRow()
    {
        notices.Show("a", "m");
        notices.Show("a", "n");
        notices.Show("b", "m");

        Assert.Equal(3, notices.Active.Count);
        Assert.Equal(3, notices.Bar.Children.Count);
        Assert.Equal([1, 2, 3], notices.Active.Select(notice => notice.Identifier));
    }

    [Fact]
    public void DismissRemovesTheRowAndEmptiesTheSegmentWhenItWasTheLast()
    {
        notices.Show("a", "m");

        bool dismissed = notices.Dismiss(1);

        Assert.True(dismissed);
        Assert.Empty(notices.Active);
        Assert.Empty(notices.Bar.Children);
        Assert.Empty(notices.Segment.Nodes);
    }

    [Fact]
    public void DismissKeepsTheOtherNotices()
    {
        notices.Show("a", "m");
        notices.Show("b", "n");

        notices.Dismiss(1);

        Assert.Equal("b", Assert.Single(notices.Active).Source);
        Assert.Single(notices.Bar.Children);
        Assert.Same(notices.Bar, Assert.Single(notices.Segment.Nodes));
    }

    [Fact]
    public void DismissOfAnUnknownNoticeChangesNothing()
    {
        notices.Show("a", "m");

        bool dismissed = notices.Dismiss(99);

        Assert.False(dismissed);
        Assert.Single(notices.Active);
    }

    [Fact]
    public void DismissingTwiceReportsFalseTheSecondTime()
    {
        notices.Show("a", "m");
        notices.Dismiss(1);

        Assert.False(notices.Dismiss(1));
    }

    [Fact]
    public void DismissForgetsTheBehaviorsOfTheRow()
    {
        notices.Show("a", "m");

        notices.Dismiss(1);

        window.Verify(mock => mock.Unregister(It.Is<IEnumerable<SceneNode>>(nodes => nodes.Count() == 3)), Times.Once);
    }

    [Fact]
    public async Task ClickHandlerOfTheDismissButtonDismissesItsNoticeAndStopsBubbling()
    {
        notices.Show("a", "m");
        notices.Show("b", "n");
        NodeBehavior behavior = behaviors[0];

        await behavior.HandlersFor("Click").Single().Invoke(CallArguments.Empty);

        Assert.True(behavior.StopsBubbling);
        Assert.Equal("b", Assert.Single(notices.Active).Source);
    }

    [Fact]
    public void SegmentAnnouncesTheAppearanceAndRemovalOfNoticesButNotARepeat()
    {
        int changes = 0;
        notices.Segment.Changed = () => changes++;

        notices.Show("a", "m");
        notices.Show("a", "m");
        notices.Dismiss(1);

        Assert.Equal(2, changes);
    }
}
