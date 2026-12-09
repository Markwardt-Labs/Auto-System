namespace Markwardt.ControlScript.Tests;

public sealed class PlatformScrollTests : IDisposable
{
    public PlatformScrollTests()
    {
        scroll = b.Node(SceneWidgetKind.ScrollView).With("Width", 200.0).With("Height", 100.0).Add(b.Column(b.Box(150, 400)));
        harness = new PlatformHarness(b.Window(b.Column(scroll)));
    }

    private readonly SceneBuilder b = new();

    private readonly SceneNode scroll;

    private readonly PlatformHarness harness;

    private double MaximumScroll => scroll.ContentSize.Height - harness.Services.Geometry.GetViewport(scroll).Height;

    public void Dispose()
        => harness.Dispose();

    [Fact]
    public void WheelScrollsAScrollView()
    {
        harness.Window.InjectWheel(50, 50, 0, -1);

        Assert.Equal(48, scroll.ScrollY, 3);
        harness.Observer.Verify(observer => observer.Scrolled(scroll, 0, 48), Times.Once);
    }

    [Fact]
    public void WheelUpScrollsBackAndClampsAtTheTop()
    {
        harness.Window.InjectWheel(50, 50, 0, -2);
        harness.Window.InjectWheel(50, 50, 0, 5);

        Assert.Equal(0, scroll.ScrollY, 3);
    }

    [Fact]
    public void WheelClampsAtTheEndOfTheContent()
    {
        harness.Window.InjectWheel(50, 50, 0, -100);

        Assert.Equal(MaximumScroll, scroll.ScrollY, 3);
        Assert.True(scroll.ScrollY > 0);
    }

    [Fact]
    public void ScrollingMovesTheContentOnTheNextLayout()
    {
        SceneNode content = scroll.Children[0];
        double before = content.Bounds.Y;

        harness.Window.InjectWheel(50, 50, 0, -1);
        harness.Controller.Render();

        Assert.Equal(before - 48, content.Bounds.Y, 3);
    }

    [Fact]
    public void AHandledWheelEventDoesNotScroll()
    {
        harness.Observer.Setup(observer => observer.Wheel(It.IsAny<SceneNode>(), It.IsAny<UiWheelArgs>())).Returns(true);

        harness.Window.InjectWheel(50, 50, 0, -1);

        Assert.Equal(0, scroll.ScrollY);
    }

    [Fact]
    public void WheelOutsideTheScrollViewDoesNothing()
    {
        harness.Window.InjectWheel(300, 250, 0, -1);

        Assert.Equal(0, scroll.ScrollY);
    }

    [Fact]
    public void ShiftWheelScrollsHorizontallyWhenTheAxisAllowsIt()
    {
        SceneNode both = b.Node(SceneWidgetKind.ScrollView).With("Width", 100.0).With("Height", 100.0).With("Axis", "Horizontal").Add(b.Row(b.Box(400, 50).With("Shrink", 0.0)));
        using PlatformHarness other = new(b.Window(b.Column(both)));

        other.Window.InjectWheel(50, 50, 0, -1, ModifierKey.Shift);

        Assert.Equal(48, both.ScrollX, 3);
        Assert.Equal(0, both.ScrollY);
    }

    [Fact]
    public void DraggingTheScrollBarThumbScrollsProportionally()
    {
        ScrollbarGeometry bars = harness.Services.Geometry.GetScrollbars(scroll);
        SceneRect thumb = bars.VerticalThumb!.Value;
        SceneRect track = bars.VerticalTrack!.Value;
        double x = scroll.Bounds.X + thumb.X + (thumb.Width / 2);
        double startY = scroll.Bounds.Y + thumb.Y + (thumb.Height / 2);
        double halfway = startY + ((track.Height - thumb.Height) / 2);

        harness.Window.InjectPointerDown(x, startY);
        harness.Window.InjectPointerMove(x, halfway);

        Assert.Equal(MaximumScroll / 2, scroll.ScrollY, 1);

        harness.Window.InjectPointerMove(x, scroll.Bounds.Bottom + 500);
        harness.Window.InjectPointerUp(x, scroll.Bounds.Bottom + 500);

        Assert.Equal(MaximumScroll, scroll.ScrollY, 3);
        harness.Observer.Verify(observer => observer.Click(It.IsAny<SceneNode>(), It.IsAny<UiPointerArgs>()), Times.Never);
    }

    [Fact]
    public void ClickingTheScrollBarTrackJumpsThere()
    {
        ScrollbarGeometry bars = harness.Services.Geometry.GetScrollbars(scroll);
        SceneRect track = bars.VerticalTrack!.Value;
        double x = scroll.Bounds.X + track.X + (track.Width / 2);
        double y = scroll.Bounds.Y + track.Y + track.Height - 2;

        harness.Window.InjectClick(x, y);

        Assert.Equal(MaximumScroll, scroll.ScrollY, 3);
    }
}
