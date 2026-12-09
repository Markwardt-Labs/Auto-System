namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class PlatformFocusTests : IDisposable
{
    public PlatformFocusTests()
    {
        one = b.Node(SceneWidgetKind.Button, "One");
        two = b.Node(SceneWidgetKind.Button, "Two");
        three = b.Node(SceneWidgetKind.CheckBox, "Three");
        harness = new PlatformHarness(b.Window(b.Column(one, two, three)));
    }

    private readonly SceneBuilder b = new();

    private readonly SceneNode one;

    private readonly SceneNode two;

    private readonly SceneNode three;

    private readonly PlatformHarness harness;

    public void Dispose()
        => harness.Dispose();

    [Fact]
    public void TabMovesFocusThroughTheTabOrderAndWraps()
    {
        harness.Press(Key.Tab);
        Assert.True(one.Focused);

        harness.Press(Key.Tab);
        Assert.True(two.Focused);

        harness.Press(Key.Tab);
        harness.Press(Key.Tab);
        Assert.True(one.Focused);
        harness.Observer.Verify(observer => observer.FocusChanged(two, true), Times.Once);
        harness.Observer.Verify(observer => observer.FocusChanged(two, false), Times.Once);
    }

    [Fact]
    public void ShiftTabMovesBackwards()
    {
        harness.Press(Key.Tab, ModifierKey.Shift);

        Assert.True(three.Focused);
        Assert.Same(three, harness.Controller.Focused);
    }

    [Fact]
    public void ClickingAFocusableNodeFocusesIt()
    {
        harness.Click(two);

        Assert.True(two.Focused);
        harness.Observer.Verify(observer => observer.FocusChanged(two, true), Times.Once);
    }

    [Fact]
    public void AKeyDownHandlerThatHandlesTabKeepsFocusWhereItIs()
    {
        harness.Observer.Setup(observer => observer.KeyDown(It.IsAny<SceneNode>(), It.Is<UiKeyArgs>(args => args.Key == Key.Tab))).Returns(true);

        harness.Press(Key.Tab);

        Assert.Null(harness.Controller.Focused);
    }

    [Fact]
    public void KeyEventsGoToTheFocusedNodeWithTheirPayload()
    {
        harness.Press(Key.Tab);

        harness.Window.InjectKeyDown(Key.S, ModifierKey.Control, repeat: true);
        harness.Window.InjectKeyUp(Key.S, ModifierKey.Control);

        harness.Observer.Verify(observer => observer.KeyDown(one, It.Is<UiKeyArgs>(args => args.Key == Key.S && args.Modifiers == ModifierKey.Control && args.Repeat)), Times.Once);
        harness.Observer.Verify(observer => observer.KeyUp(one, It.Is<UiKeyArgs>(args => args.Key == Key.S)), Times.Once);
    }

    [Fact]
    public void KeyEventsGoToTheRootWhenNothingHasFocus()
    {
        harness.Press(Key.Escape);

        harness.Observer.Verify(observer => observer.KeyDown(harness.Root, It.Is<UiKeyArgs>(args => args.Key == Key.Escape)), Times.Once);
    }

    [Fact]
    public void SpaceTogglesAFocusedCheckBox()
    {
        harness.Controller.Focus(three);

        harness.Press(Key.Space);

        Assert.True(three.Properties.Get("Checked", false));
        harness.Observer.Verify(observer => observer.Changed(three, "Checked", true), Times.Once);
    }

    [Fact]
    public void ProgrammaticFocusIsReported()
    {
        harness.Controller.Focus(two);

        Assert.True(two.Focused);
        harness.Observer.Verify(observer => observer.FocusChanged(two, true), Times.Once);
    }

    [Fact]
    public void WindowFocusChangesAreReported()
    {
        harness.Window.InjectFocus(false);
        harness.Window.InjectFocus(true);

        harness.Observer.Verify(observer => observer.WindowFocusChanged(false), Times.Once);
        harness.Observer.Verify(observer => observer.WindowFocusChanged(true), Times.Once);
    }
}
