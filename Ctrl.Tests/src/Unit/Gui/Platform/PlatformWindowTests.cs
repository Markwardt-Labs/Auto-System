namespace Markwardt.ControlScript.Tests;

public sealed class PlatformWindowTests : IDisposable
{
    public PlatformWindowTests()
    {
        button = b.Node(SceneWidgetKind.Button, "Go");
        button.Tooltip = "Runs it";
        input = b.Node(SceneWidgetKind.Input);
        harness = new PlatformHarness(b.Window(b.Column(button, input)).With("Background", "#336699"), 320, 200);
    }

    private readonly SceneBuilder b = new();

    private readonly SceneNode button;

    private readonly SceneNode input;

    private readonly PlatformHarness harness;

    public void Dispose()
        => harness.Dispose();

    [Fact]
    public void ClosingRaisesACloseRequestAndClosesTheWindow()
    {
        harness.Window.InjectCloseRequest();

        harness.Observer.Verify(observer => observer.CloseRequested(It.IsAny<WindowCloseRequest>()), Times.Once);
        Assert.True(harness.Window.IsClosed);
        Assert.True(harness.Controller.IsClosed);
        Assert.Empty(harness.Platform.Windows);
    }

    [Fact]
    public void ACancelledCloseRequestKeepsTheWindowOpen()
    {
        harness.Observer.Setup(observer => observer.CloseRequested(It.IsAny<WindowCloseRequest>())).Callback<WindowCloseRequest>(request => request.Cancel());

        harness.Window.InjectCloseRequest();

        Assert.False(harness.Window.IsClosed);
        Assert.False(harness.Controller.IsClosed);
    }

    [Fact]
    public void ADeferredCloseRequestWaitsForTheObserverToCloseTheWindow()
    {
        WindowCloseRequest? captured = null;
        harness.Observer.Setup(observer => observer.CloseRequested(It.IsAny<WindowCloseRequest>())).Callback<WindowCloseRequest>(request =>
        {
            captured = request;
            request.Defer();
        });

        harness.Window.InjectCloseRequest();
        Assert.False(harness.Window.IsClosed);
        Assert.True(captured!.IsDeferred);

        harness.Controller.Close();
        Assert.True(harness.Window.IsClosed);
    }

    [Fact]
    public void RequestCloseGoesThroughTheObserver()
    {
        harness.Observer.Setup(observer => observer.CloseRequested(It.IsAny<WindowCloseRequest>())).Callback<WindowCloseRequest>(request => request.Cancel());

        harness.Controller.RequestClose();

        Assert.False(harness.Window.IsClosed);
        harness.Observer.Verify(observer => observer.CloseRequested(It.IsAny<WindowCloseRequest>()), Times.Once);
    }

    [Fact]
    public void ClosedControllersIgnoreFurtherInput()
    {
        harness.Controller.Close();

        harness.Window.InjectClick(10, 10);

        harness.Observer.Verify(observer => observer.Press(It.IsAny<SceneNode>(), It.IsAny<UiPointerArgs>()), Times.Never);
        Assert.False(harness.Controller.Render());
    }

    [Fact]
    public void RenderPresentsTheSceneAndOnlyWhenSomethingChanged()
    {
        Assert.Equal(1, harness.Window.PresentCount);
        using SKBitmap frame = harness.Window.Capture()!;
        Assert.Equal(320, frame.Width);
        Assert.Equal(200, frame.Height);
        Assert.Equal(new SKColor(0x33, 0x66, 0x99), frame.GetPixel(300, 190));

        Assert.False(harness.Controller.Render());
        Assert.Equal(1, harness.Window.PresentCount);

        harness.Move(button);
        Assert.True(harness.Controller.Render());
        Assert.Equal(2, harness.Window.PresentCount);
    }

    [Fact]
    public void ChangingTheSceneRepaintsOnTheNextRender()
    {
        button.Text = "Changed";

        Assert.True(harness.Controller.Render());
    }

    [Fact]
    public void ResizeRelayoutsAndPresentsABitmapOfTheNewSize()
    {
        harness.Window.InjectResize(500, 300);

        Assert.True(harness.Controller.Render());
        using SKBitmap frame = harness.Window.Capture()!;
        Assert.Equal(500, frame.Width);
        Assert.Equal(300, frame.Height);
        harness.Observer.Verify(observer => observer.Resized(500, 300), Times.Once);
        Assert.Equal(500, harness.Root.Bounds.Width, 3);
    }

    [Fact]
    public void HighDpiWindowsGetABitmapScaledByTheirScale()
    {
        harness.Window.InjectScale(2);

        Assert.True(harness.Controller.Render());
        using SKBitmap frame = harness.Window.Capture()!;
        Assert.Equal(640, frame.Width);
        Assert.Equal(400, frame.Height);
        harness.Observer.Verify(observer => observer.ScaleChanged(2), Times.Once);
    }

    [Fact]
    public void DroppedFilesAreReported()
    {
        harness.Window.InjectDrop(["/tmp/a.txt", "/tmp/b.txt"], 4, 5);

        harness.Observer.Verify(observer => observer.FilesDropped(It.Is<IReadOnlyList<string>>(paths => paths.SequenceEqual(new[] { "/tmp/a.txt", "/tmp/b.txt" })), 4, 5), Times.Once);
    }

    [Fact]
    public void TheCaretBlinksOnTheVirtualClock()
    {
        harness.Focus(input);
        Assert.True(harness.Controller.CaretVisible);

        harness.Platform.Advance(400);
        harness.Controller.Tick();
        Assert.True(harness.Controller.CaretVisible);

        harness.Platform.Advance(200);
        harness.Controller.Tick();
        Assert.False(harness.Controller.CaretVisible);
        Assert.False(input.Properties.Get("CaretVisible", true));

        harness.Platform.Advance(500);
        harness.Controller.Tick();
        Assert.True(harness.Controller.CaretVisible);
    }

    [Fact]
    public void TypingMakesTheCaretVisibleAgain()
    {
        harness.Focus(input);
        harness.Platform.Advance(600);
        harness.Controller.Tick();
        Assert.False(harness.Controller.CaretVisible);

        harness.Type("a");

        Assert.True(harness.Controller.CaretVisible);
    }

    [Fact]
    public void TheTooltipShowsAfterTheHoverDelayOnTheVirtualClock()
    {
        harness.Move(button);

        harness.Controller.Tick();
        Assert.Null(harness.Controller.TooltipNode);

        harness.Platform.Advance(499);
        harness.Controller.Tick();
        Assert.Null(harness.Controller.TooltipNode);

        harness.Platform.Advance(2);
        harness.Controller.Tick();
        Assert.Same(button, harness.Controller.TooltipNode);
        harness.Observer.Verify(observer => observer.TooltipChanged(button), Times.Once);
    }

    [Fact]
    public void TheTooltipHidesWhenThePointerMovesAway()
    {
        harness.Move(button);
        harness.Platform.Advance(600);
        harness.Controller.Tick();

        harness.Move(input);

        Assert.Null(harness.Controller.TooltipNode);
        harness.Observer.Verify(observer => observer.TooltipChanged(null), Times.Once);
    }

    [Fact]
    public void TheTooltipDelayCanBeChanged()
    {
        harness.Controller.TooltipDelayMilliseconds = 100;
        harness.Move(button);
        harness.Platform.Advance(101);

        harness.Controller.Tick();

        Assert.Same(button, harness.Controller.TooltipNode);
    }

    [Fact]
    public void ASpinnerKeepsRepaintingOnTick()
    {
        SceneNode spinner = b.Node(SceneWidgetKind.Progress).With("Variant", "Spinner");
        using PlatformHarness animated = new(b.Window(b.Column(spinner)));
        Assert.False(animated.Controller.Render());

        animated.Platform.Advance(20);

        Assert.True(animated.Controller.Tick());
    }

    [Fact]
    public void ExposeEventsForceAFrame()
    {
        harness.Window.RequestRedraw();

        Assert.True(harness.Controller.Render());
    }

    [Fact]
    public void UndecoratedWindowsReportResizeBordersAndDragRegions()
    {
        SceneNode drag = b.Node(SceneWidgetKind.Row).With("Height", 40.0);
        drag.WindowDrag = true;
        SceneNode closeButton = b.Node(SceneWidgetKind.Button, "x");
        drag.AddChild(closeButton);
        SceneNode body = b.Node(SceneWidgetKind.Row).With("Height", 100.0);
        SceneNode root = b.Window(b.Column(drag, body)).With("Decorated", false);
        using PlatformHarness frameless = new(root, 300, 200, new PlatformWindowOptions { Width = 300, Height = 200, Decorated = false });
        IWindowHitTest hit = frameless.Window.HitTester!;

        Assert.Equal(WindowHitArea.ResizeTopLeft, hit.HitTest(1, 1));
        Assert.Equal(WindowHitArea.ResizeRight, hit.HitTest(298, 100));
        Assert.Equal(WindowHitArea.ResizeBottom, hit.HitTest(150, 199));
        Assert.Equal(WindowHitArea.ResizeBottomRight, hit.HitTest(299, 199));
        Assert.Equal(WindowHitArea.Draggable, hit.HitTest(150, 20));
        Assert.Equal(WindowHitArea.Normal, hit.HitTest(closeButton.Bounds.X + (closeButton.Bounds.Width / 2), closeButton.Bounds.Y + (closeButton.Bounds.Height / 2)));
        Assert.Equal(WindowHitArea.Normal, hit.HitTest(150, 150));
    }

    [Fact]
    public void ResizeBorderComesFromTheWindowProperty()
    {
        SceneNode root = b.Window(b.Column(b.Text("x"))).With("Decorated", false).With("ResizeBorder", 20.0);
        using PlatformHarness frameless = new(root, 300, 200, new PlatformWindowOptions { Width = 300, Height = 200, Decorated = false });

        Assert.Equal(WindowHitArea.ResizeLeft, frameless.Window.HitTester!.HitTest(15, 100));
    }

    [Fact]
    public void ResizeBordersAreOffForFixedSizeWindows()
    {
        using PlatformHarness fixedSize = new(b.Window(b.Column(b.Text("x"))).With("Decorated", false), 300, 200, new PlatformWindowOptions { Width = 300, Height = 200, Decorated = false, Resizable = false });

        Assert.Equal(WindowHitArea.Normal, fixedSize.Window.HitTester!.HitTest(1, 1));
    }

    [Fact]
    public void ResizeBordersAreOffWhileMaximized()
    {
        using PlatformHarness frameless = new(b.Window(b.Column(b.Text("x"))).With("Decorated", false), 300, 200, new PlatformWindowOptions { Width = 300, Height = 200, Decorated = false });
        frameless.Window.Maximize();

        Assert.Equal(WindowHitArea.Normal, frameless.Window.HitTester!.HitTest(1, 1));
    }

    [Fact]
    public void HoveringAResizeBorderShowsAResizeCursor()
    {
        using PlatformHarness frameless = new(b.Window(b.Column(b.Text("x"))).With("Decorated", false), 300, 200, new PlatformWindowOptions { Width = 300, Height = 200, Decorated = false });

        frameless.Window.InjectPointerMove(298, 100);
        Assert.Equal(SceneCursorShape.ResizeHorizontal, frameless.Window.Cursor);

        frameless.Window.InjectPointerMove(150, 199);
        Assert.Equal(SceneCursorShape.ResizeVertical, frameless.Window.Cursor);
    }

    private PlatformHarness TitleBarHarness(out SceneNode bar, out Dictionary<SceneWindowButton, SceneRect> buttons)
    {
        bar = b.Node(SceneWidgetKind.TitleBar);
        SceneNode root = b.Window(b.Column(bar)).With("Decorated", false).With("Title", "Notes");
        PlatformHarness frameless = new(root, 400, 200, new PlatformWindowOptions { Width = 400, Height = 200, Decorated = false });
        buttons = frameless.Services.Geometry.GetTitleBar(bar).Buttons.ToDictionary(entry => entry.Key, entry => entry.Value);
        return frameless;
    }

    private void ClickTitleButton(PlatformHarness frameless, SceneNode bar, SceneRect rect)
        => frameless.Window.InjectClick(bar.Bounds.X + rect.X + (rect.Width / 2), bar.Bounds.Y + rect.Y + (rect.Height / 2));

    [Fact]
    public void TheTitleBarIsADragRegionButItsButtonsAreNot()
    {
        using PlatformHarness frameless = TitleBarHarness(out SceneNode bar, out Dictionary<SceneWindowButton, SceneRect> buttons);
        SceneRect close = buttons[SceneWindowButton.Close];

        Assert.Equal(WindowHitArea.Draggable, frameless.Window.HitTester!.HitTest(bar.Bounds.X + 40, bar.Bounds.Y + 12));
        Assert.Equal(WindowHitArea.Normal, frameless.Window.HitTester!.HitTest(bar.Bounds.X + close.X + (close.Width / 2), bar.Bounds.Y + close.Y + (close.Height / 2)));
    }

    [Fact]
    public void TitleBarButtonsMinimizeMaximizeRestoreAndClose()
    {
        using PlatformHarness frameless = TitleBarHarness(out SceneNode bar, out Dictionary<SceneWindowButton, SceneRect> buttons);

        ClickTitleButton(frameless, bar, buttons[SceneWindowButton.Minimize]);
        Assert.True(frameless.Window.IsMinimized);

        ClickTitleButton(frameless, bar, buttons[SceneWindowButton.Maximize]);
        Assert.True(frameless.Window.IsMaximized);

        ClickTitleButton(frameless, bar, buttons[SceneWindowButton.Maximize]);
        Assert.False(frameless.Window.IsMaximized);

        frameless.Observer.Verify(observer => observer.WindowButtonPressed(SceneWindowButton.Minimize), Times.Once);
        ClickTitleButton(frameless, bar, buttons[SceneWindowButton.Close]);
        frameless.Observer.Verify(observer => observer.CloseRequested(It.IsAny<WindowCloseRequest>()), Times.Once);
        Assert.True(frameless.Window.IsClosed);
    }

    [Fact]
    public void ReleasingOutsideATitleButtonDoesNotPressIt()
    {
        using PlatformHarness frameless = TitleBarHarness(out SceneNode bar, out Dictionary<SceneWindowButton, SceneRect> buttons);
        SceneRect minimize = buttons[SceneWindowButton.Minimize];

        frameless.Window.InjectPointerDown(bar.Bounds.X + minimize.X + (minimize.Width / 2), bar.Bounds.Y + minimize.Y + (minimize.Height / 2));
        frameless.Window.InjectPointerUp(bar.Bounds.X + 30, bar.Bounds.Y + 10);

        Assert.False(frameless.Window.IsMinimized);
        frameless.Observer.Verify(observer => observer.WindowButtonPressed(It.IsAny<SceneWindowButton>()), Times.Never);
    }

    [Fact]
    public void AnObserverCanTakeOverATitleButton()
    {
        using PlatformHarness frameless = TitleBarHarness(out SceneNode bar, out Dictionary<SceneWindowButton, SceneRect> buttons);
        frameless.Observer.Setup(observer => observer.WindowButtonPressed(SceneWindowButton.Close)).Returns(true);

        ClickTitleButton(frameless, bar, buttons[SceneWindowButton.Close]);

        Assert.False(frameless.Window.IsClosed);
    }

    [Fact]
    public void DecoratedWindowsInstallNoHitTest()
        => Assert.Null(harness.Window.HitTester);

    [Fact]
    public void APopupClosesWhenItLosesFocus()
    {
        using PlatformHarness popup = new(b.Window(b.Column(b.Text("menu"))), 100, 100, new PlatformWindowOptions { Width = 100, Height = 100, Kind = WindowKind.Popup });

        popup.Window.InjectFocus(false);

        Assert.True(popup.Window.IsClosed);
    }

    [Fact]
    public void ANormalWindowStaysOpenWhenItLosesFocus()
    {
        harness.Window.InjectFocus(false);

        Assert.False(harness.Window.IsClosed);
    }

    [Fact]
    public void TheFactoryWiresEveryCollaborator()
    {
        IWindowController controller = new IWindowController.Factory(new GuiServices()).Create(harness.Platform, harness.Window, b.Window(), Mock.Of<IWindowObserver>());

        Assert.True(controller.Render());
        controller.Dispose();
    }
}
