namespace Markwardt.ControlScript.Tests;

public sealed class FlexLayoutTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    [Fact]
    public void RowPlacesChildrenLeftToRightAtTheirSize()
    {
        SceneNode first = b.Box(50, 20);
        SceneNode second = b.Box(70, 30);
        SceneNode row = b.Row(first, second);
        harness.Layout(b.Window(row), 400, 300);

        row.AssertFrame(0, 0, 400, 30);
        first.AssertFrame(0, 0, 50, 20);
        second.AssertFrame(50, 0, 70, 30);
    }

    [Fact]
    public void ColumnPlacesChildrenTopToBottomAndStretchesWidth()
    {
        SceneNode first = b.Row().With("Height", 20.0);
        SceneNode second = b.Row().With("Height", 30.0);
        SceneNode column = b.Column(first, second);
        harness.Layout(b.Window(column), 400, 300);

        column.AssertFrame(0, 0, 400, 50);
        first.AssertFrame(0, 0, 400, 20);
        second.AssertFrame(0, 20, 400, 30);
    }

    [Fact]
    public void GrowDistributesFreeSpaceByFactor()
    {
        SceneNode fixedBox = b.Box(100, 20);
        SceneNode one = b.Box(50, 20).With("Grow", 1);
        SceneNode three = b.Box(50, 20).With("Grow", 3);
        harness.Layout(b.Window(b.Row(fixedBox, one, three)), 400, 300);

        fixedBox.AssertFrame(0, 0, 100, 20);
        one.AssertFrame(100, 0, 100, 20);
        three.AssertFrame(200, 0, 200, 20);
    }

    [Fact]
    public void GrowRespectsMaximumAndRedistributes()
    {
        SceneNode capped = b.Box(0, 20).With("Grow", 1).With("MaximumWidth", 100);
        SceneNode free = b.Box(0, 20).With("Grow", 1);
        harness.Layout(b.Window(b.Row(capped, free)), 400, 300);

        capped.AssertFrame(0, 0, 100, 20);
        free.AssertFrame(100, 0, 300, 20);
    }

    [Fact]
    public void ShrinkTakesBackOverflowProportionally()
    {
        SceneNode first = b.Box(300, 20);
        SceneNode second = b.Box(300, 20);
        harness.Layout(b.Window(b.Row(first, second)), 400, 300);

        first.AssertFrame(0, 0, 200, 20);
        second.AssertFrame(200, 0, 200, 20);
    }

    [Fact]
    public void ShrinkZeroKeepsTheItemAtItsSize()
    {
        SceneNode rigid = b.Box(300, 20).With("Shrink", 0);
        SceneNode soft = b.Box(300, 20);
        harness.Layout(b.Window(b.Row(rigid, soft)), 400, 300);

        rigid.AssertFrame(0, 0, 300, 20);
        soft.AssertFrame(300, 0, 100, 20);
    }

    [Fact]
    public void MinimumWidthLimitsShrinking()
    {
        SceneNode first = b.Box(300, 20).With("MinimumWidth", 250);
        SceneNode second = b.Box(300, 20);
        harness.Layout(b.Window(b.Row(first, second)), 400, 300);

        first.AssertFrame(0, 0, 250, 20);
        second.AssertFrame(250, 0, 150, 20);
    }

    [Fact]
    public void BasisSetsTheStartingSize()
    {
        SceneNode box = b.Box(50, 20).With("Basis", 120);
        harness.Layout(b.Window(b.Row(box)), 400, 300);

        box.AssertFrame(0, 0, 120, 20);
    }

    [Theory]
    [InlineData("Start", 0, 100)]
    [InlineData("Center", 100, 200)]
    [InlineData("End", 200, 300)]
    [InlineData("SpaceBetween", 0, 300)]
    [InlineData("SpaceAround", 50, 250)]
    public void JustifyDistributesAlongTheMainAxis(string mode, double firstX, double secondX)
    {
        SceneNode first = b.Box(100, 20);
        SceneNode second = b.Box(100, 20);
        harness.Layout(b.Window(b.Row(first, second).With("Justify", mode)), 400, 300);

        Assert.Equal(firstX, first.Frame.X, 2);
        Assert.Equal(secondX, second.Frame.X, 2);
    }

    [Fact]
    public void JustifySpaceEvenlyLeavesEqualGaps()
    {
        SceneNode first = b.Box(100, 20);
        SceneNode second = b.Box(100, 20);
        harness.Layout(b.Window(b.Row(first, second).With("Justify", "SpaceEvenly")), 400, 300);

        Assert.Equal(200.0 / 3, first.Frame.X, 2);
        Assert.Equal(200.0 / 3 * 2 + 100, second.Frame.X, 2);
    }

    [Theory]
    [InlineData("Start", 0)]
    [InlineData("Center", 40)]
    [InlineData("End", 80)]
    public void AlignPositionsOnTheCrossAxis(string mode, double expectedY)
    {
        SceneNode box = b.Box(50, 20);
        harness.Layout(b.Window(b.Row(box).With("Height", 100).With("Align", mode)), 400, 300);

        box.AssertFrame(0, expectedY, 50, 20);
    }

    [Fact]
    public void StretchFillsTheCrossAxisUnlessSized()
    {
        SceneNode stretched = b.Row().With("Width", 50);
        SceneNode sized = b.Box(50, 30);
        harness.Layout(b.Window(b.Row(stretched, sized).With("Height", 100)), 400, 300);

        stretched.AssertFrame(0, 0, 50, 100);
        sized.AssertFrame(50, 0, 50, 30);
    }

    [Fact]
    public void AlignSelfOverridesTheContainerAlignment()
    {
        SceneNode box = b.Box(50, 20).With("AlignSelf", "End");
        SceneNode other = b.Box(50, 20);
        harness.Layout(b.Window(b.Row(box, other).With("Height", 100).With("Align", "Start")), 400, 300);

        box.AssertFrame(0, 80, 50, 20);
        other.AssertFrame(50, 0, 50, 20);
    }

    [Fact]
    public void GapSeparatesChildren()
    {
        SceneNode a = b.Box(50, 20);
        SceneNode c = b.Box(50, 20);
        SceneNode d = b.Box(50, 20);
        harness.Layout(b.Window(b.Row(a, c, d).With("Gap", 10)), 400, 300);

        c.AssertFrame(60, 0, 50, 20);
        d.AssertFrame(120, 0, 50, 20);
    }

    [Fact]
    public void RowGapAndColumnGapApplyToTheirAxes()
    {
        SceneNode a = b.Box(50, 20);
        SceneNode c = b.Box(50, 20);
        harness.Layout(b.Window(b.Column(a, c).With("RowGap", 7).With("ColumnGap", 99)), 400, 300);

        c.AssertFrame(0, 27, 50, 20);
    }

    [Fact]
    public void WrapStartsANewLineWhenTheRowIsFull()
    {
        SceneNode a = b.Box(80, 20);
        SceneNode c = b.Box(80, 20);
        SceneNode d = b.Box(80, 20);
        SceneNode row = b.Row(a, c, d).With("Wrap", true).With("Gap", 10).With("Width", 200);
        harness.Layout(b.Window(row), 400, 300);

        a.AssertFrame(0, 0, 80, 20);
        c.AssertFrame(90, 0, 80, 20);
        d.AssertFrame(0, 30, 80, 20);
        row.AssertFrame(0, 0, 200, 50);
    }

    [Fact]
    public void PaddingInsetsTheContentBox()
    {
        SceneNode child = b.Row().With("Height", 20);
        SceneNode column = b.Column(child).With("Padding", 10);
        harness.Layout(b.Window(column), 400, 300);

        column.AssertFrame(0, 0, 400, 40);
        child.AssertFrame(10, 10, 380, 20);
    }

    [Fact]
    public void PaddingVariantsOverrideTheShorthand()
    {
        SceneNode child = b.Row().With("Height", 20);
        SceneNode column = b.Column(child).With("Padding", new[] { 4.0, 8.0 }).With("PaddingTop", 1);
        harness.Layout(b.Window(column), 400, 300);

        child.AssertFrame(8, 1, 384, 20);
        column.AssertFrame(0, 0, 400, 25);
    }

    [Fact]
    public void BorderCountsInsideTheBorderBox()
    {
        SceneNode child = b.Row().With("Height", 20);
        SceneNode column = b.Column(child).With("BorderWidth", 2).With("Padding", 3);
        harness.Layout(b.Window(column), 400, 300);

        child.AssertFrame(5, 5, 390, 20);
        column.AssertFrame(0, 0, 400, 30);
    }

    [Fact]
    public void MarginSitsOutsideTheBorderBox()
    {
        SceneNode child = b.Row().With("Height", 20).With("Margin", 5);
        SceneNode column = b.Column(child);
        harness.Layout(b.Window(column), 400, 300);

        child.AssertFrame(5, 5, 390, 20);
        column.AssertFrame(0, 0, 400, 30);
    }

    [Fact]
    public void BorderBoxWidthIncludesPaddingOfAFixedSizeNode()
    {
        SceneNode child = b.Column().With("Width", 100).With("Height", 50).With("Padding", 10);
        SceneNode inner = b.Row().With("Height", 5);
        child.AddChild(inner);
        harness.Layout(b.Window(b.Row(child)), 400, 300);

        child.AssertFrame(0, 0, 100, 50);
        inner.AssertFrame(10, 10, 80, 5);
    }

    [Fact]
    public void InvisibleChildrenTakeNoSpace()
    {
        SceneNode hidden = b.Box(50, 20);
        hidden.Visible = false;
        SceneNode shown = b.Box(50, 20);
        harness.Layout(b.Window(b.Row(hidden, shown)), 400, 300);

        shown.AssertFrame(0, 0, 50, 20);
        Assert.False(hidden.IsLaidOut);
    }

    [Fact]
    public void SpacerPushesFollowingChildrenToTheEnd()
    {
        SceneNode spacer = b.Node(SceneWidgetKind.Spacer);
        SceneNode last = b.Box(60, 20);
        harness.Layout(b.Window(b.Row(b.Box(40, 20), spacer, last)), 400, 300);

        spacer.AssertFrame(40, 0, 300, 20);
        last.AssertFrame(340, 0, 60, 20);
    }

    [Fact]
    public void NestedContainersSizeToContent()
    {
        SceneNode inner = b.Column(b.Box(30, 10), b.Box(50, 15)).With("AlignSelf", "Start");
        SceneNode outer = b.Row(inner, b.Box(20, 5)).With("Align", "Start");
        harness.Layout(b.Window(outer), 400, 300);

        inner.AssertFrame(0, 0, 50, 25);
        outer.AssertFrame(0, 0, 400, 25);
    }

    [Fact]
    public void AutomaticMinimumKeepsLeafWidgetsFromShrinkingBelowTheirContent()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "OK");
        SceneNode wide = b.Box(500, 20);
        harness.Layout(b.Window(b.Row(button, wide)), 100, 300);

        Assert.Equal(50, button.Frame.Width, 2);
        Assert.Equal(50, wide.Frame.Width, 2);
    }
}
