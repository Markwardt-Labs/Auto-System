namespace Markwardt.ControlScript.Tests;

public sealed class SizingLayoutTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    [Fact]
    public void PercentWidthResolvesAgainstTheParentContentBox()
    {
        SceneNode half = b.Row().With("Width", "50%").With("Height", 20);
        harness.Layout(b.Window(b.Row(half).With("Padding", 10)), 420, 300);

        half.AssertFrame(10, 10, 200, 20);
    }

    [Fact]
    public void PercentHeightNeedsADefiniteParentHeight()
    {
        SceneNode child = b.Row().With("Height", "50%").With("Width", 30);
        SceneNode parent = b.Row(child).With("Height", 200).With("Align", "Start");
        harness.Layout(b.Window(parent), 400, 300);

        child.AssertFrame(0, 0, 30, 100);
    }

    [Fact]
    public void AspectRatioDerivesTheMissingDimension()
    {
        SceneNode box = b.Row().With("Width", 100).With("AspectRatio", 2);
        harness.Layout(b.Window(b.Row(box).With("Align", "Start")), 400, 300);

        box.AssertFrame(0, 0, 100, 50);
    }

    [Fact]
    public void AspectRatioFromHeight()
    {
        SceneNode box = b.Row().With("Height", 40).With("AspectRatio", 2.5);
        harness.Layout(b.Window(b.Row(box)), 400, 300);

        box.AssertFrame(0, 0, 100, 40);
    }

    [Fact]
    public void MaximumWidthClampsAStretchedChild()
    {
        SceneNode child = b.Row().With("Height", 10).With("MaximumWidth", 120);
        harness.Layout(b.Window(b.Column(child)), 400, 300);

        child.AssertFrame(0, 0, 120, 10);
    }

    [Fact]
    public void MinimumHeightRaisesTheSize()
    {
        SceneNode child = b.Row().With("Height", 10).With("MinimumHeight", 30);
        harness.Layout(b.Window(b.Column(child)), 400, 300);

        child.AssertFrame(0, 0, 400, 30);
    }

    [Fact]
    public void AbsoluteChildLeavesFlowAndUsesTopAndLeft()
    {
        SceneNode overlay = b.Box(50, 30).With("Position", "Absolute").With("Top", 10).With("Left", 20);
        SceneNode flowing = b.Box(40, 20);
        SceneNode row = b.Row(overlay, flowing).With("Height", 100);
        harness.Layout(b.Window(row), 400, 300);

        overlay.AssertFrame(20, 10, 50, 30);
        flowing.AssertFrame(0, 0, 40, 20);
    }

    [Fact]
    public void AbsoluteChildAnchorsToBottomAndRight()
    {
        SceneNode overlay = b.Box(50, 30).With("Position", "Absolute").With("Right", 10).With("Bottom", 5);
        SceneNode row = b.Row(overlay).With("Height", 100);
        harness.Layout(b.Window(row), 400, 300);

        overlay.AssertFrame(340, 65, 50, 30);
    }

    [Fact]
    public void AbsoluteChildStretchesBetweenOppositeOffsets()
    {
        SceneNode overlay = b.Row().With("Position", "Absolute").With("Left", 10).With("Right", 10).With("Top", 0).With("Bottom", 0);
        SceneNode row = b.Row(overlay).With("Height", 100);
        harness.Layout(b.Window(row), 400, 300);

        overlay.AssertFrame(10, 0, 380, 100);
    }

    [Fact]
    public void AbsolutePositionIsRelativeToTheBorderInnerEdge()
    {
        SceneNode overlay = b.Box(10, 10).With("Position", "Absolute").With("Top", 0).With("Left", 0);
        SceneNode row = b.Row(overlay).With("Height", 100).With("BorderWidth", 3);
        harness.Layout(b.Window(row), 400, 300);

        overlay.AssertFrame(3, 3, 10, 10);
    }

    [Fact]
    public void StackOrderReordersPaintingButNotTreeOrder()
    {
        SceneNode back = b.Box(10, 10).With("StackOrder", 5);
        SceneNode front = b.Box(10, 10);
        SceneNode stack = b.Node(SceneWidgetKind.Stack).Add(back, front);
        harness.Layout(b.Window(stack), 400, 300);

        Assert.Equal([front, back], stack.PaintOrder.ToArray());
        Assert.Equal([back, front], stack.Children.ToArray());
    }

    [Fact]
    public void OverflowHiddenDoesNotChangeLayout()
    {
        SceneNode big = b.Box(500, 20).With("Shrink", 0);
        SceneNode row = b.Row(big).With("Overflow", "Hidden");
        harness.Layout(b.Window(row), 400, 300);

        big.AssertFrame(0, 0, 500, 20);
        Assert.Equal(SceneOverflowMode.Hidden, row.Computed.Overflow);
    }

    [Fact]
    public void BoundsAreInWindowCoordinates()
    {
        SceneNode inner = b.Box(10, 10);
        SceneNode outer = b.Column(inner).With("Padding", 7).With("Margin", 3);
        SceneNode window = b.Window(outer);
        harness.Layout(window, 400, 300);

        Assert.Equal(new SceneRect(10, 10, 10, 10), inner.Bounds);
        Assert.Equal(new SceneRect(3, 3, 394, 24), outer.Bounds);
    }

    [Fact]
    public void SameInputsGiveSameLayoutAfterRepeating()
    {
        SceneNode child = b.Row().With("Height", 20).With("Grow", 1);
        SceneNode window = b.Window(b.Row(child, b.Box(10, 10)));
        harness.Layout(window, 400, 300);
        SceneRect first = child.Bounds;
        harness.Layout(window, 400, 300);

        Assert.Equal(first, child.Bounds);
    }
}
