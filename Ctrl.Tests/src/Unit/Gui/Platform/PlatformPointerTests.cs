namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class PlatformPointerTests : IDisposable
{
    public PlatformPointerTests()
    {
        first = b.Node(SceneWidgetKind.Button, "First");
        second = b.Node(SceneWidgetKind.Button, "Second");
        harness = new PlatformHarness(b.Window(b.Column(first, second).With("Gap", 20)));
    }

    private readonly SceneBuilder b = new();

    private readonly SceneNode first;

    private readonly SceneNode second;

    private readonly PlatformHarness harness;

    public void Dispose()
        => harness.Dispose();

    [Fact]
    public void ClickingAButtonRaisesClickOnThatNode()
    {
        harness.Click(first);

        harness.Observer.Verify(observer => observer.Press(first, It.IsAny<UiPointerArgs>()), Times.Once);
        harness.Observer.Verify(observer => observer.Release(first, It.IsAny<UiPointerArgs>()), Times.Once);
        harness.Observer.Verify(observer => observer.Click(first, It.Is<UiPointerArgs>(args => args.Button == MouseButton.Left && args.ClickCount == 1)), Times.Once);
        harness.Observer.Verify(observer => observer.Click(second, It.IsAny<UiPointerArgs>()), Times.Never);
    }

    [Fact]
    public void ClickPayloadIsRelativeToTheNode()
    {
        harness.Window.InjectClick(first.Bounds.X + 5, first.Bounds.Y + 7);

        harness.Observer.Verify(observer => observer.Click(first, It.Is<UiPointerArgs>(args => Math.Abs(args.X - 5) < 0.01 && Math.Abs(args.Y - 7) < 0.01 && Math.Abs(args.WindowX - (first.Bounds.X + 5)) < 0.01)), Times.Once);
    }

    [Fact]
    public void ClickingADisabledButtonRaisesNoClick()
    {
        first.Enabled = false;
        harness.Controller.Invalidate();

        harness.Click(first);

        harness.Observer.Verify(observer => observer.Click(It.IsAny<SceneNode>(), It.IsAny<UiPointerArgs>()), Times.Never);
    }

    [Fact]
    public void ReleasingOnAnotherNodeRaisesNoClick()
    {
        (double firstX, double firstY) = harness.Center(first);
        (double secondX, double secondY) = harness.Center(second);

        harness.Window.InjectPointerDown(firstX, firstY);
        harness.Window.InjectPointerUp(secondX, secondY);

        harness.Observer.Verify(observer => observer.Click(It.IsAny<SceneNode>(), It.IsAny<UiPointerArgs>()), Times.Never);
        harness.Observer.Verify(observer => observer.Release(first, It.IsAny<UiPointerArgs>()), Times.Once);
    }

    [Fact]
    public void SecondQuickClickRaisesDoubleClickAfterClick()
    {
        harness.Click(first, clickCount: 2);

        harness.Observer.Verify(observer => observer.DoubleClick(first, It.Is<UiPointerArgs>(args => args.ClickCount == 2)), Times.Once);
        harness.Observer.Verify(observer => observer.Click(first, It.IsAny<UiPointerArgs>()), Times.Once);
    }

    [Fact]
    public void RightClickRaisesRightClickAndNoClick()
    {
        harness.Click(first, MouseButton.Right);

        harness.Observer.Verify(observer => observer.RightClick(first, It.Is<UiPointerArgs>(args => args.Button == MouseButton.Right)), Times.Once);
        harness.Observer.Verify(observer => observer.Click(It.IsAny<SceneNode>(), It.IsAny<UiPointerArgs>()), Times.Never);
    }

    [Fact]
    public void ModifiersTravelWithTheClick()
    {
        harness.Click(first, modifiers: ModifierKey.Control | ModifierKey.Shift);

        harness.Observer.Verify(observer => observer.Click(first, It.Is<UiPointerArgs>(args => args.Modifiers == (ModifierKey.Control | ModifierKey.Shift))), Times.Once);
    }

    [Fact]
    public void MovingRaisesEnterAndLeaveAndTracksHover()
    {
        harness.Move(first);
        Assert.True(first.Hovered);
        Assert.Same(first, harness.Controller.Hovered);
        harness.Observer.Verify(observer => observer.PointerEnter(first, It.IsAny<UiPointerArgs>()), Times.Once);

        harness.Move(second);

        Assert.False(first.Hovered);
        Assert.True(second.Hovered);
        harness.Observer.Verify(observer => observer.PointerLeave(first, It.IsAny<UiPointerArgs>()), Times.Once);
        harness.Observer.Verify(observer => observer.PointerEnter(second, It.IsAny<UiPointerArgs>()), Times.Once);
        harness.Observer.Verify(observer => observer.PointerMove(second, It.IsAny<UiPointerArgs>()), Times.Once);
    }

    [Fact]
    public void LeavingTheWindowClearsHover()
    {
        harness.Move(first);

        harness.Window.InjectPointerLeave();

        Assert.False(first.Hovered);
        Assert.Null(harness.Controller.Hovered);
        harness.Observer.Verify(observer => observer.PointerLeave(first, It.IsAny<UiPointerArgs>()), Times.Once);
    }

    [Fact]
    public void ButtonIsPressedWhileTheButtonIsDown()
    {
        (double x, double y) = harness.Center(first);

        harness.Window.InjectPointerDown(x, y);
        Assert.True(first.Pressed);

        harness.Window.InjectPointerUp(x, y);
        Assert.False(first.Pressed);
    }

    [Fact]
    public void CursorFollowsTheHoveredWidget()
    {
        SceneNode input = b.Node(SceneWidgetKind.Input);
        using PlatformHarness other = new(b.Window(b.Column(input)));

        other.Move(input);

        Assert.Equal(SceneCursorShape.Text, other.Window.Cursor);
    }

    [Fact]
    public void EnterOrSpaceOnAFocusedButtonClicksIt()
    {
        harness.Press(Key.Tab);
        harness.Press(Key.Enter);
        harness.Press(Key.Space);

        harness.Observer.Verify(observer => observer.Click(first, It.IsAny<UiPointerArgs>()), Times.Exactly(2));
    }
}
