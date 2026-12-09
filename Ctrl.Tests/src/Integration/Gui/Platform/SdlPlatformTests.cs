namespace Markwardt.ControlScript.Tests;

[Collection("Display")]
[Trait("Category", "Display")]
[Trait("Category", "Slow")]
public sealed class SdlPlatformTests : IDisposable
{
    public SdlPlatformTests()
        => platform = new SdlPlatform();

    private readonly SceneBuilder b = new();

    private readonly SdlPlatform platform;

    private readonly List<IDisposable> disposables = [];

    public void Dispose()
    {
        foreach (IDisposable disposable in disposables)
        {
            disposable.Dispose();
        }

        platform.Dispose();
    }

    private (SdlPlatformWindow Window, SdlEventPusher Pusher) Open(PlatformWindowOptions? options = null)
    {
        SdlPlatformWindow window = (SdlPlatformWindow)platform.CreateWindow(options ?? new PlatformWindowOptions { Title = "ctrl display test", Width = 320, Height = 200 });
        disposables.Add(window);
        SdlEventPusher pusher = new(window.Id);
        disposables.Add(pusher);
        return (window, pusher);
    }

    private (IWindowController Controller, Mock<IWindowObserver> Observer) Attach(SdlPlatformWindow window, SceneNode root)
    {
        Mock<IWindowObserver> observer = new();
        IWindowController controller = new IWindowController.Factory(new GuiServices(measurer: new FakeTextMeasurer())).Create(platform, window, root, observer.Object);
        disposables.Add(controller);
        return (controller, observer);
    }

    private void Pump()
    {
        for (int round = 0; round < 3; round++)
        {
            platform.PumpEvents(10);
        }
    }

    private SceneNode SampleScene(out SceneNode swatch, out SceneNode button, out SceneNode input)
    {
        swatch = b.Box(60, 40).With("Background", "#ff0000");
        button = b.Node(SceneWidgetKind.Button, "Go");
        input = b.Node(SceneWidgetKind.Input).With("Width", 200.0);
        return b.Window(b.Column(swatch, button, input).With("Align", "Start")).With("Background", "#336699");
    }

    [DisplayFact]
    public void PlatformInitializesAndListsDisplays()
    {
        Assert.StartsWith("SDL3 (", platform.Name);
        Assert.False(platform.IsHeadless);
        IReadOnlyList<DisplayInfo> displays = platform.GetDisplays();
        Assert.NotEmpty(displays);
        Assert.True(displays[0].IsPrimary);
        Assert.True(displays[0].Width > 0 && displays[0].Height > 0);
        Assert.True(platform.NowMilliseconds >= 0);
    }

    [DisplayFact]
    public void WindowsReportTheirTitleAndSize()
    {
        (SdlPlatformWindow window, _) = Open(new PlatformWindowOptions { Title = "Hello", Width = 300, Height = 180 });

        Assert.Equal("Hello", window.Title);
        Assert.Equal(300, window.Width);
        Assert.Equal(180, window.Height);
        Assert.True(window.Scale >= 1);
        Assert.Contains(window, platform.Windows);

        window.SetTitle("Changed");
        window.SetCursor(SceneCursorShape.Pointer);
        window.SetCursor(SceneCursorShape.ResizeHorizontal);
        Assert.Equal("Changed", window.Title);
    }

    [DisplayFact]
    public void ARenderedSceneIsPresentedAndItsPixelsCanBeReadBack()
    {
        (SdlPlatformWindow window, _) = Open();
        SceneNode root = SampleScene(out SceneNode swatch, out _, out _);
        (IWindowController controller, _) = Attach(window, root);

        Assert.True(controller.Render());
        Assert.False(window.NeedsRedraw);
        Pump();

        using SKBitmap frame = window.Capture()!;
        Assert.Equal(320, frame.Width);
        Assert.Equal(200, frame.Height);
        SKColor inside = frame.GetPixel((int)(swatch.Bounds.X + 30), (int)(swatch.Bounds.Y + 20));
        Assert.Equal(new SKColor(255, 0, 0), inside);
        Assert.Equal(new SKColor(0x33, 0x66, 0x99), frame.GetPixel(310, 190));
    }

    [DisplayFact]
    public void BitmapsOfEitherByteOrderPresentWithTheirOwnColors()
    {
        (SdlPlatformWindow window, _) = Open(new PlatformWindowOptions { Width = 64, Height = 48 });

        foreach (SKColorType type in new[] { SKColorType.Rgba8888, SKColorType.Bgra8888, SKColorType.Rgb565 })
        {
            using SKBitmap bitmap = new(new SKImageInfo(64, 48, type, SKAlphaType.Premul));
            bitmap.Erase(new SKColor(200, 100, 40));
            window.Present(bitmap);
            using SKBitmap read = window.Capture()!;

            SKColor pixel = read.GetPixel(10, 10);
            Assert.InRange(pixel.Red, 192, 208);
            Assert.InRange(pixel.Green, 92, 108);
            Assert.InRange(pixel.Blue, 32, 48);
        }
    }

    [XwdFact]
    public void ThePresentedPixelsReachTheXServer()
    {
        (SdlPlatformWindow window, _) = Open();
        SceneNode root = SampleScene(out SceneNode swatch, out _, out _);
        (IWindowController controller, _) = Attach(window, root);
        controller.Render();
        Pump();
        window.RequestRedraw();
        controller.Render();
        Pump();
        uint properties = SDL3.SDL.GetWindowProperties(window.Handle);
        uint xid = (uint)SDL3.SDL.GetNumberProperty(properties, "SDL.window.x11.window", 0);
        Assert.NotEqual(0u, xid);

        XwdImage image = XwdImage.Capture(xid);

        Assert.Equal(320, image.Width);
        Assert.Equal(new SKColor(255, 0, 0), image.GetPixel((int)(swatch.Bounds.X + 30), (int)(swatch.Bounds.Y + 20)));
        Assert.Equal(new SKColor(0x33, 0x66, 0x99), image.GetPixel(310, 190));
    }

    [DisplayFact]
    public void ASyntheticClickProducesAClickEvent()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode root = SampleScene(out _, out SceneNode button, out _);
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, root);
        controller.Render();

        pusher.Click(button.Bounds.X + 10, button.Bounds.Y + 5);
        Pump();

        observer.Verify(o => o.PointerEnter(button, It.IsAny<UiPointerArgs>()), Times.Once);
        observer.Verify(o => o.Press(button, It.IsAny<UiPointerArgs>()), Times.Once);
        observer.Verify(o => o.Click(button, It.Is<UiPointerArgs>(args => args.Button == MouseButton.Left)), Times.Once);
        Assert.True(button.Focused);
    }

    [DisplayFact]
    public void ARightClickAndADoubleClickAreTranslated()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode root = SampleScene(out _, out SceneNode button, out _);
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, root);
        controller.Render();

        pusher.Click(button.Bounds.X + 10, button.Bounds.Y + 5, 3);
        pusher.Click(button.Bounds.X + 10, button.Bounds.Y + 5, 1, 2);
        Pump();

        observer.Verify(o => o.RightClick(button, It.IsAny<UiPointerArgs>()), Times.Once);
        observer.Verify(o => o.DoubleClick(button, It.Is<UiPointerArgs>(args => args.ClickCount == 2)), Times.Once);
    }

    [DisplayFact]
    public void SyntheticTextAndKeysEditAnInput()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode root = SampleScene(out _, out _, out SceneNode input);
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, root);
        controller.Render();
        pusher.Click(input.Bounds.X + 10, input.Bounds.Y + 5);
        pusher.Text("héllo");
        pusher.Key(SDL3.SDL.Keycode.Backspace);
        pusher.Key(SDL3.SDL.Keycode.A, SDL3.SDL.Keymod.LCtrl);
        pusher.Key(SDL3.SDL.Keycode.C, SDL3.SDL.Keymod.LCtrl);
        Pump();

        Assert.Equal("héll", input.Properties.Get("Value", string.Empty));
        observer.Verify(o => o.Changed(input, "Value", "héll"), Times.Once);
        Assert.Equal("héll", platform.Clipboard.Read());
    }

    [DisplayFact]
    public void KeyEventsCarryNamesAndModifiers()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode root = SampleScene(out _, out _, out _);
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, root);
        controller.Render();

        pusher.Key(SDL3.SDL.Keycode.S, SDL3.SDL.Keymod.LCtrl | SDL3.SDL.Keymod.LShift, repeat: true);
        pusher.Key(SDL3.SDL.Keycode.S, SDL3.SDL.Keymod.LCtrl, down: false);
        pusher.Key(SDL3.SDL.Keycode.LCtrl);
        Pump();

        observer.Verify(o => o.KeyDown(It.IsAny<SceneNode>(), It.Is<UiKeyArgs>(args => args.Key == Key.S && args.Modifiers == (ModifierKey.Control | ModifierKey.Shift) && args.Repeat)), Times.Once);
        observer.Verify(o => o.KeyUp(It.IsAny<SceneNode>(), It.Is<UiKeyArgs>(args => args.Key == Key.S)), Times.Once);
        observer.Verify(o => o.KeyDown(It.IsAny<SceneNode>(), It.IsAny<UiKeyArgs>()), Times.Once);
    }

    [DisplayFact]
    public void TabMovesFocusThroughSyntheticKeys()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode root = SampleScene(out _, out SceneNode button, out SceneNode input);
        (IWindowController controller, _) = Attach(window, root);
        controller.Render();

        pusher.Key(SDL3.SDL.Keycode.Tab);
        pusher.Key(SDL3.SDL.Keycode.Tab);
        Pump();

        Assert.True(input.Focused);
        Assert.False(button.Focused);
    }

    [DisplayFact]
    public void ASyntheticWheelScrollsAScrollView()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode scroll = b.Node(SceneWidgetKind.ScrollView).With("Width", 200.0).With("Height", 100.0).Add(b.Column(b.Box(150, 400)));
        (IWindowController controller, _) = Attach(window, b.Window(b.Column(scroll)));
        controller.Render();

        pusher.Wheel(50, 50, 0, -2);
        Pump();

        Assert.Equal(96, scroll.ScrollY, 3);
    }

    [DisplayFact]
    public void ASyntheticDragMovesASlider()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode slider = b.Node(SceneWidgetKind.Slider).With("Width", 200.0);
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, b.Window(b.Column(slider)));
        controller.Render();
        SceneRect track = new GuiServices().Geometry.GetSliderTrack(slider);
        double y = slider.Bounds.Y + 10;

        pusher.Motion(slider.Bounds.X + track.X, y);
        pusher.Button(slider.Bounds.X + track.X, y, 1, true);
        pusher.Motion(slider.Bounds.X + track.X + (track.Width * 0.75), y);
        pusher.Button(slider.Bounds.X + track.X + (track.Width * 0.75), y, 1, false);
        Pump();

        Assert.Equal(75, slider.Properties.Get("Value", -1.0), 0);
        observer.Verify(o => o.Changed(slider, "Value", It.IsAny<object?>()), Times.AtLeastOnce);
    }

    [DisplayFact]
    public void ACloseRequestCanBeCancelledOrAllowed()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, SampleScene(out _, out _, out _));
        controller.Render();
        observer.Setup(o => o.CloseRequested(It.IsAny<WindowCloseRequest>())).Callback<WindowCloseRequest>(request => request.Cancel());

        pusher.CloseRequest();
        Pump();
        Assert.False(window.IsClosed);

        observer.Setup(o => o.CloseRequested(It.IsAny<WindowCloseRequest>()));
        pusher.CloseRequest();
        Pump();

        Assert.True(window.IsClosed);
        Assert.Empty(platform.Windows);
        observer.Verify(o => o.CloseRequested(It.IsAny<WindowCloseRequest>()), Times.Exactly(2));
    }

    [DisplayFact]
    public void FocusDropAndCompositionEventsAreTranslated()
    {
        (SdlPlatformWindow window, SdlEventPusher pusher) = Open();
        SceneNode root = SampleScene(out _, out _, out SceneNode input);
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, root);
        controller.Render();
        controller.Focus(input);

        pusher.Focus(false);
        pusher.Focus(true);
        pusher.DropFile("/tmp/dropped.txt", 7, 9);
        pusher.Composition("ka", 0, 2);
        Pump();

        observer.Verify(o => o.WindowFocusChanged(false), Times.AtLeastOnce);
        observer.Verify(o => o.WindowFocusChanged(true), Times.AtLeastOnce);
        observer.Verify(o => o.FilesDropped(It.Is<IReadOnlyList<string>>(paths => paths.SequenceEqual(new[] { "/tmp/dropped.txt" })), 7, 9), Times.Once);
        Assert.Equal("ka", input.Properties.Get("Composition", string.Empty));
    }

    [DisplayFact]
    public void ResizingTheWindowRelayoutsAndPresentsANewSize()
    {
        (SdlPlatformWindow window, _) = Open();
        (IWindowController controller, Mock<IWindowObserver> observer) = Attach(window, SampleScene(out _, out _, out _));
        controller.Render();

        window.SetSize(480, 260);
        Pump();
        Pump();

        Assert.Equal(480, window.Width);
        Assert.Equal(260, window.Height);
        Assert.True(controller.Render());
        using SKBitmap frame = window.Capture()!;
        Assert.Equal((int)Math.Round(480 * window.Scale), frame.Width);
        observer.Verify(o => o.Resized(480, 260), Times.AtLeastOnce);
    }

    [DisplayFact]
    public void TheClipboardRoundTripsText()
    {
        platform.Clipboard.Write("clipboard text ✓");

        Assert.True(platform.Clipboard.HasText);
        Assert.Equal("clipboard text ✓", platform.Clipboard.Read());

        platform.Clipboard.Clear();
        Assert.Equal(string.Empty, platform.Clipboard.Read());
    }

    [DisplayFact]
    public void UndecoratedAndTransparentWindowsCanBeCreated()
    {
        (SdlPlatformWindow window, _) = Open(new PlatformWindowOptions { Width = 200, Height = 100, Decorated = false, Transparent = true, Resizable = false, AlwaysOnTop = true });
        SceneNode root = b.Window(b.Column(b.Text("frameless")));
        (IWindowController controller, _) = Attach(window, root);

        Assert.False(window.Decorated);
        Assert.True(controller.Render());
    }

    [DisplayFact]
    public void MinimizeMaximizeRestoreAndSizeLimitsDoNotThrow()
    {
        (SdlPlatformWindow window, _) = Open();

        window.SetSizeLimits(100, 80, 900, 700);
        window.SetResizable(false);
        window.SetResizable(true);
        window.Maximize();
        window.Restore();
        window.StartTextInput();
        window.SetTextInputArea(1, 2, 3, 4);
        window.StopTextInput();
        window.Focus();
        Pump();

        Assert.False(window.IsClosed);
    }

    [DisplayFact]
    public void ClosingAWindowDestroysItAndForgetsIt()
    {
        (SdlPlatformWindow window, _) = Open();

        window.Close();

        Assert.True(window.IsClosed);
        Assert.Empty(platform.Windows);
        window.Close();
    }

    [DisplayFact]
    public void WakeInterruptsAWaitingPump()
    {
        platform.Wake();

        Assert.Equal(0, platform.PumpEvents(2000));
    }
}
