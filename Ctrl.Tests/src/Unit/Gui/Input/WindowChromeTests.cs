namespace Markwardt.ControlScript.Tests;

public sealed class WindowChromeTests
{
    public WindowChromeTests()
        => hitTester = new HitTester(harness.Geometry);

    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    private readonly HitTester hitTester;

    private SceneNode Undecorated(SceneNode window, double width = 400, double height = 300)
    {
        window.Properties.Set("Decorated", false);
        window.Properties.Set("Title", "Notes");
        harness.Layout(window, width, height);
        return window;
    }

    [Fact]
    public void TitleBarSpansTheWindowWidthAndSizesToItsContent()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar);
        Undecorated(b.Window(b.Column(bar)));

        Assert.Equal(400, bar.Frame.Width);
        Assert.Equal(25 + 12, bar.Frame.Height, 3);
    }

    [Fact]
    public void TitleBarShowsAllThreeButtonsByDefaultRightAligned()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar);
        Undecorated(b.Window(b.Column(bar)));

        TitleBarGeometry geometry = harness.Geometry.GetTitleBar(bar);

        Assert.Equal([SceneWindowButton.Minimize, SceneWindowButton.Maximize, SceneWindowButton.Close], geometry.Buttons.Select(button => button.Key).ToArray());
        Assert.Equal(400 - 12, geometry.Buttons[2].Value.Right, 3);
        Assert.Equal(harness.Metrics.TitleBarButtonWidth, geometry.Buttons[0].Value.Width);
        Assert.Equal(geometry.Buttons[1].Value.Right, geometry.Buttons[2].Value.X, 3);
        Assert.True(geometry.Title.Right <= geometry.Buttons[0].Value.X);
        Assert.Equal(12, geometry.Title.X, 3);
    }

    [Fact]
    public void ButtonsPropertyChoosesAndOrdersTheButtons()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar).With("Buttons", new[] { "Close", "Minimize" });
        SceneNode second = b.Node(SceneWidgetKind.TitleBar).With("Buttons", new[] { "WindowButton.Maximize", ".Close", "Bogus" });
        SceneNode none = b.Node(SceneWidgetKind.TitleBar).With("Buttons", Array.Empty<string>());
        Undecorated(b.Window(b.Column(bar, second, none)));

        Assert.Equal([SceneWindowButton.Close, SceneWindowButton.Minimize], harness.Geometry.TitleBarButtons(bar).ToArray());
        Assert.Equal([SceneWindowButton.Maximize, SceneWindowButton.Close], harness.Geometry.TitleBarButtons(second).ToArray());
        Assert.Empty(harness.Geometry.GetTitleBar(none).Buttons);
        Assert.Equal(376, harness.Geometry.GetTitleBar(none).Title.Width, 3);
    }

    [Fact]
    public void ButtonPartSizeAndTitleTextAreHonored()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar).With("Title", "Custom");
        bar.PartStyle("Button").Properties.Set("Width", 60);
        bar.PartStyle("Button").Properties.Set("Height", 30);
        Undecorated(b.Window(b.Column(bar)));

        TitleBarGeometry geometry = harness.Geometry.GetTitleBar(bar);

        Assert.Equal("Custom", harness.Geometry.TitleBarText(bar));
        Assert.Equal(60, geometry.Buttons[0].Value.Width);
        Assert.Equal(30, geometry.Buttons[0].Value.Height);
        Assert.Equal(30 + 12, bar.Frame.Height, 3);
    }

    [Fact]
    public void TitleDefaultsToTheWindowTitle()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar);
        Undecorated(b.Window(b.Column(bar)));

        Assert.Equal("Notes", harness.Geometry.TitleBarText(bar));
    }

    [Fact]
    public void HitOnAWindowButtonReportsWhichButton()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar);
        SceneNode window = Undecorated(b.Window(b.Column(bar)));
        TitleBarGeometry geometry = harness.Geometry.GetTitleBar(bar);

        foreach (KeyValuePair<SceneWindowButton, SceneRect> button in geometry.Buttons)
        {
            SceneWindowHit hit = hitTester.HitWindow(window, bar.Bounds.X + button.Value.X + 5, bar.Bounds.Y + button.Value.Y + 5);

            Assert.Equal(SceneWindowHitKind.Button, hit.Kind);
            Assert.Equal(button.Key, hit.Button);
            Assert.Same(bar, hit.Node);
            Assert.Equal(button.Key, hitTester.HitTitleButton(bar, bar.Bounds.X + button.Value.X + 5, bar.Bounds.Y + button.Value.Y + 5));
        }
    }

    [Fact]
    public void TitleBarBackgroundAndTitleAreADragRegion()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar);
        SceneNode window = Undecorated(b.Window(b.Column(bar)));

        SceneWindowHit onTitle = hitTester.HitWindow(window, 30, 18);
        SceneWindowHit onPadding = hitTester.HitWindow(window, 200, 18);

        Assert.Equal(SceneWindowHitKind.Drag, onTitle.Kind);
        Assert.Equal(SceneWindowHitKind.Drag, onPadding.Kind);
        Assert.Same(bar, onPadding.Node);
        Assert.Null(onPadding.Button);
    }

    [Fact]
    public void WindowDragNodeIsADragRegionForItsDescendantsToo()
    {
        SceneNode label = b.Text("A custom header");
        SceneNode header = b.Row(label).With("Height", 40);
        header.WindowDrag = true;
        SceneNode other = b.Row().With("Height", 40);
        SceneNode window = Undecorated(b.Window(b.Column(header, other)));

        Assert.Equal(SceneWindowHitKind.Drag, hitTester.HitWindow(window, 380, 20).Kind);
        SceneWindowHit onText = hitTester.HitWindow(window, 10, 10);
        Assert.Equal(SceneWindowHitKind.Drag, onText.Kind);
        Assert.Same(header, onText.Node);
        Assert.Equal(SceneWindowHitKind.Client, hitTester.HitWindow(window, 380, 60).Kind);
    }

    [Fact]
    public void InteractiveControlInsideADragRegionIsNotADragRegion()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Menu");
        SceneNode header = b.Row(button).With("Height", 40);
        header.WindowDrag = true;
        SceneNode window = Undecorated(b.Window(b.Column(header)));

        SceneWindowHit hit = hitTester.HitWindow(window, 10, 10);

        Assert.Equal(SceneWindowHitKind.Client, hit.Kind);
        Assert.Same(button, hit.Node);
    }

    [Fact]
    public void ResizeBorderReturnsTheEdgeAtEachSideAndCorner()
    {
        SceneNode window = Undecorated(b.Window(b.Box(100, 100)));

        Assert.Equal(SceneResizeEdge.North, hitTester.HitWindow(window, 200, 2).Edge);
        Assert.Equal(SceneResizeEdge.South, hitTester.HitWindow(window, 200, 298).Edge);
        Assert.Equal(SceneResizeEdge.West, hitTester.HitWindow(window, 2, 150).Edge);
        Assert.Equal(SceneResizeEdge.East, hitTester.HitWindow(window, 398, 150).Edge);
        Assert.Equal(SceneResizeEdge.NorthWest, hitTester.HitWindow(window, 2, 2).Edge);
        Assert.Equal(SceneResizeEdge.NorthEast, hitTester.HitWindow(window, 398, 2).Edge);
        Assert.Equal(SceneResizeEdge.SouthWest, hitTester.HitWindow(window, 2, 298).Edge);
        Assert.Equal(SceneResizeEdge.SouthEast, hitTester.HitWindow(window, 398, 298).Edge);
        Assert.Equal(SceneWindowHitKind.Resize, hitTester.HitWindow(window, 2, 150).Kind);
    }

    [Fact]
    public void ResizeBorderWidthIsConfigurableAndDefaultsToSix()
    {
        SceneNode window = Undecorated(b.Window(b.Box(100, 100)));

        Assert.Equal(SceneWindowHitKind.Resize, hitTester.HitWindow(window, 5.5, 150).Kind);
        Assert.NotEqual(SceneWindowHitKind.Resize, hitTester.HitWindow(window, 6.5, 150).Kind);
        window.Properties.Set("ResizeBorder", 12);
        Assert.Equal(SceneWindowHitKind.Resize, hitTester.HitWindow(window, 11, 150).Kind);
        Assert.NotEqual(SceneWindowHitKind.Resize, hitTester.HitWindow(window, 13, 150).Kind);
    }

    [Fact]
    public void ResizeBorderWinsOverControlsAtTheEdge()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Edge").With("Grow", 1);
        SceneNode window = Undecorated(b.Window(b.Row(button)));

        Assert.Equal(SceneWindowHitKind.Resize, hitTester.HitWindow(window, 1, 10).Kind);
    }

    [Fact]
    public void DecoratedOrNonResizableWindowsHaveNoResizeBorder()
    {
        SceneNode decorated = b.Window(b.Box(100, 100));
        harness.Layout(decorated, 400, 300);
        SceneNode fixedSize = Undecorated(b.Window(b.Box(100, 100)));
        fixedSize.Properties.Set("Resizable", false);

        Assert.NotEqual(SceneWindowHitKind.Resize, hitTester.HitWindow(decorated, 1, 150).Kind);
        Assert.NotEqual(SceneWindowHitKind.Resize, hitTester.HitWindow(fixedSize, 1, 150).Kind);
    }

    [Fact]
    public void PointsOutsideTheWindowHitNothing()
    {
        SceneNode window = Undecorated(b.Window());

        SceneWindowHit hit = hitTester.HitWindow(window, 500, 10);

        Assert.Equal(SceneWindowHitKind.None, hit.Kind);
        Assert.Null(hit.Node);
    }

    [Fact]
    public void InteractionTrackerTracksTheHoveredAndPressedButton()
    {
        SceneNode bar = b.Node(SceneWidgetKind.TitleBar);
        SceneNode window = Undecorated(b.Window(b.Column(bar)));
        InteractionTracker tracker = new(hitTester, new FocusManager());
        SceneRect close = harness.Geometry.GetTitleBar(bar).Buttons[2].Value;
        double x = bar.Bounds.X + close.X + 5;
        double y = bar.Bounds.Y + close.Y + 5;

        tracker.PointerMove(window, x, y);
        Assert.Equal(SceneWindowButton.Close, bar.HoveredButton);
        tracker.PointerDown(window, x, y);
        Assert.Equal(SceneWindowButton.Close, bar.PressedButton);
        tracker.PointerUp(window, x, y);
        Assert.Null(bar.PressedButton);
        tracker.PointerMove(window, 20, 15);
        Assert.Null(bar.HoveredButton);
    }
}
