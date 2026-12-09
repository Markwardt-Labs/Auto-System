namespace Markwardt.ControlScript.Tests;

public sealed class SegmentsTests
{
    private readonly Mock<IWindowInstance> window = new();

    private SceneNode Node(string key)
        => new(key, SceneWidgetKind.Text);

    [Fact]
    public void AStaticSegmentHoldsItsNodes()
    {
        SceneNode a = Node("a");
        StaticSegment segment = new([a]);

        Assert.Same(a, Assert.Single(segment.Nodes));
    }

    [Fact]
    public void AGroupConcatenatesItsSegmentsInOrder()
    {
        SceneNode a = Node("a");
        SceneNode b = Node("b");
        SceneNode c = Node("c");
        SegmentGroup group = new();

        group.Add(new StaticSegment([a]));
        group.Add(new StaticSegment([b, c]));

        Assert.Equal([a, b, c], group.Nodes);
    }

    [Fact]
    public void AnEmptyGroupHasNoNodes()
        => Assert.Empty(new SegmentGroup().Nodes);

    [Fact]
    public void AChangeInANestedSegmentBubblesUp()
    {
        SegmentGroup outer = new();
        SegmentGroup inner = new();
        outer.Add(inner);
        int changed = 0;
        outer.Changed = () => changed++;

        inner.Changed?.Invoke();

        Assert.Equal(1, changed);
    }

    [Fact]
    public void ASwitchSegmentShowsOneBranchAtATime()
    {
        BuildLifetime lifetime = new(window.Object);
        SwitchSegment segment = new(window.Object, lifetime);
        SceneNode first = Node("a");
        SceneNode second = Node("b");

        segment.Show(0, _ => new StaticSegment([first]));
        Assert.Equal([first], segment.Nodes);
        Assert.Equal(0, segment.Branch);
        segment.Show(1, _ => new StaticSegment([second]));

        Assert.Equal([second], segment.Nodes);
        Assert.Equal(1, segment.Branch);
    }

    [Fact]
    public void ASwitchSegmentShowingNothingIsEmpty()
    {
        SwitchSegment segment = new(window.Object, new BuildLifetime(window.Object));

        segment.Show(-1, null);

        Assert.Empty(segment.Nodes);
        Assert.Equal(-1, segment.Branch);
    }

    [Fact]
    public void ASwitchSegmentStartsWithNoBranch()
        => Assert.Equal(-1, new SwitchSegment(window.Object, new BuildLifetime(window.Object)).Branch);

    [Fact]
    public void ShowingABranchRaisesChanged()
    {
        SwitchSegment segment = new(window.Object, new BuildLifetime(window.Object));
        int changed = 0;
        segment.Changed = () => changed++;

        segment.Show(0, _ => new StaticSegment([Node("a")]));

        Assert.True(changed >= 1);
    }

    [Fact]
    public void ReplacingABranchDisposesTheOldBranchLifetime()
    {
        SwitchSegment segment = new(window.Object, new BuildLifetime(window.Object));
        Mock<IDisposable> resource = new();
        segment.Show(0, branch =>
        {
            branch.Add(resource.Object);
            return new StaticSegment([]);
        });

        segment.Show(1, _ => new StaticSegment([]));

        resource.Verify(mock => mock.Dispose(), Times.Once);
    }

    [Fact]
    public void RepeatEntryShownDefaultsToTheIndex()
    {
        RepeatEntry entry = new(NullValue.Instance, 3);

        Assert.Equal(3, entry.Shown);
        Assert.Equal(1, (entry with { Position = 1 }).Shown);
    }

    [Fact]
    public void RealizedRangesCompareByValue()
        => Assert.Equal(new RealizedRange(2, 5), new RealizedRange(2, 5));
}
