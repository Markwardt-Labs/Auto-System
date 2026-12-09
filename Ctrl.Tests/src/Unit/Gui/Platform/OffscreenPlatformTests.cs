namespace Markwardt.ControlScript.Tests;

public sealed class OffscreenPlatformTests : IDisposable
{
    private readonly OffscreenPlatform platform = new();

    public void Dispose()
        => platform.Dispose();

    [Fact]
    public void WindowsAreCreatedWithTheirOptions()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions { Title = "Notes", Width = 300, Height = 200, Kind = WindowKind.Dialog, Decorated = false, Resizable = false });

        Assert.Equal("Notes", window.Title);
        Assert.Equal(300, window.Width);
        Assert.Equal(200, window.Height);
        Assert.Equal(WindowKind.Dialog, window.Kind);
        Assert.False(window.Decorated);
        Assert.False(window.Resizable);
        Assert.Equal(1, window.Scale);
        Assert.Single(platform.Windows);
        Assert.True(platform.IsHeadless);
        Assert.Equal("Offscreen", platform.Name);
    }

    [Fact]
    public void ClosingAWindowRemovesItFromThePlatform()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());

        window.Close();

        Assert.True(window.IsClosed);
        Assert.Empty(platform.Windows);
        Assert.Empty(platform.OffscreenWindows);
    }

    [Fact]
    public void ClosedWindowsRaiseNoEvents()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());
        List<WindowEvent> events = [];
        window.EventReceived += events.Add;
        window.Close();

        window.InjectText("x");

        Assert.Empty(events);
    }

    [Fact]
    public void NewWindowsGetThePlatformScale()
    {
        platform.Scale = 1.5;

        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());

        Assert.Equal(1.5, window.Scale);
        Assert.Equal(1.5, platform.GetDisplays().Single().Scale);
    }

    [Fact]
    public void InjectedInputRaisesTheMatchingEventsInOrder()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());
        List<WindowEvent> events = [];
        window.EventReceived += events.Add;

        window.InjectClick(3, 4, MouseButton.Right, 2, ModifierKey.Shift);
        window.InjectKey(Key.A, ModifierKey.Control);
        window.InjectText("hi");
        window.InjectWheel(1, 2, 0.5, -1);
        window.InjectComposition("ka", 1, 1);
        window.InjectPointerLeave();

        Assert.IsType<PointerMoveEvent>(events[0]);
        PointerButtonEvent down = Assert.IsType<PointerButtonEvent>(events[1]);
        Assert.True(down.Pressed);
        Assert.Equal(MouseButton.Right, down.Button);
        Assert.Equal(2, down.ClickCount);
        Assert.Equal(ModifierKey.Shift, down.Modifiers);
        Assert.False(Assert.IsType<PointerButtonEvent>(events[3]).Pressed);
        KeyEvent keyDown = Assert.IsType<KeyEvent>(events[4]);
        Assert.Equal((Key.A, true, ModifierKey.Control), (keyDown.Key, keyDown.Pressed, keyDown.Modifiers));
        Assert.False(Assert.IsType<KeyEvent>(events[5]).Pressed);
        Assert.Equal("hi", Assert.IsType<TextInputEvent>(events[6]).Text);
        WheelEvent wheel = Assert.IsType<WheelEvent>(events[7]);
        Assert.Equal((0.5, -1.0), (wheel.DeltaX, wheel.DeltaY));
        TextEditingEvent composition = Assert.IsType<TextEditingEvent>(events[8]);
        Assert.Equal(("ka", 1, 1), (composition.Text, composition.Start, composition.Length));
        Assert.IsType<PointerLeaveEvent>(events[9]);
    }

    [Fact]
    public void ResizeUpdatesTheSizeAndRaisesAnEvent()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());
        ResizeEvent? resize = null;
        window.EventReceived += windowEvent => resize = windowEvent as ResizeEvent;

        window.InjectResize(800, 600);

        Assert.Equal((800, 600), (window.Width, window.Height));
        Assert.Equal((800, 600), (resize!.Width, resize.Height));
    }

    [Fact]
    public void PresentKeepsACopyThatCaptureReturns()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());
        Assert.Null(window.Capture());
        using SKBitmap bitmap = new(4, 4);
        bitmap.Erase(SKColors.Red);

        window.Present(bitmap);
        bitmap.Erase(SKColors.Blue);

        using SKBitmap captured = window.Capture()!;
        Assert.Equal(SKColors.Red, captured.GetPixel(1, 1));
        Assert.Equal(1, window.PresentCount);
        Assert.False(window.NeedsRedraw);
        window.RequestRedraw();
        Assert.True(window.NeedsRedraw);
    }

    [Fact]
    public void WindowStateCommandsAreTracked()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());

        window.Maximize();
        Assert.True(window.IsMaximized);
        window.Minimize();
        Assert.True(window.IsMinimized);
        Assert.False(window.IsMaximized);
        window.Restore();
        Assert.False(window.IsMinimized);
        window.SetTitle("New");
        window.SetCursor(SceneCursorShape.Grab);
        window.SetIcon("/tmp/icon.png");
        window.StartTextInput();

        Assert.Equal("New", window.Title);
        Assert.Equal(SceneCursorShape.Grab, window.Cursor);
        Assert.Equal("/tmp/icon.png", window.IconPath);
        Assert.True(window.IsTextInputActive);
    }

    [Fact]
    public void FocusEventsFireOnlyOnChange()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());
        List<bool> changes = [];
        window.EventReceived += windowEvent =>
        {
            if (windowEvent is FocusEvent focusEvent)
            {
                changes.Add(focusEvent.Gained);
            }
        };

        window.InjectFocus(true);
        window.InjectFocus(false);
        window.InjectFocus(false);
        window.Focus();

        Assert.Equal([false, true], changes);
    }

    [Fact]
    public void TheClipboardHoldsText()
    {
        Assert.False(platform.Clipboard.HasText);

        platform.Clipboard.Write("text");
        Assert.True(platform.Clipboard.HasText);
        Assert.Equal("text", platform.Clipboard.Read());

        platform.Clipboard.Clear();
        Assert.Equal(string.Empty, platform.Clipboard.Read());
    }

    [Fact]
    public async Task DialogsAreDeclinedUntilAProviderIsSet()
    {
        Assert.Null(await platform.Dialogs.OpenFiles(new FileDialogOptions()));
        Assert.Null(await platform.Dialogs.SaveFile(new FileDialogOptions()));
        Assert.Null(await platform.Dialogs.PickFolder(new FileDialogOptions()));
        Assert.Equal(DialogButton.Yes, await platform.Dialogs.ShowMessage(new MessageDialogOptions { Text = "Sure?", Buttons = [DialogButton.Yes, DialogButton.No] }));
        Assert.Equal(DialogButton.Okay, await platform.Dialogs.ShowMessage(new MessageDialogOptions { Text = "Hi", Buttons = [] }));
    }

    [Fact]
    public async Task ASettableProviderAnswersDialogs()
    {
        Mock<IPlatformDialogs> dialogs = new();
        dialogs.Setup(provider => provider.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(["/tmp/a.txt"]);
        dialogs.Setup(provider => provider.ShowMessage(It.Is<MessageDialogOptions>(options => options.Text == "Save?"), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Discard);
        platform.Dialogs = dialogs.Object;

        IReadOnlyList<string>? files = await platform.Dialogs.OpenFiles(new FileDialogOptions { AllowMultiple = true });
        DialogButton pressed = await platform.Dialogs.ShowMessage(new MessageDialogOptions { Text = "Save?" });

        Assert.Equal(["/tmp/a.txt"], files);
        Assert.Equal(DialogButton.Discard, pressed);
    }

    [Fact]
    public void TheVirtualClockOnlyMovesWhenAdvanced()
    {
        Assert.Equal(0, platform.NowMilliseconds);

        platform.Advance(250);
        platform.Advance(50);

        Assert.Equal(300, platform.NowMilliseconds);
        Assert.Equal(0, platform.PumpEvents(10));
        platform.Wake();
    }

    [Fact]
    public void DisposingTheOffscreenPlatformClosesItsWindows()
    {
        IOffscreenWindow window = platform.CreateWindow(new PlatformWindowOptions());

        platform.Dispose();

        Assert.True(window.IsClosed);
    }

    [Fact]
    public void ModifierFlagsListIndividualMembers()
    {
        Assert.Empty(ModifierKey.None.ToList());
        Assert.Equal([ModifierKey.Control, ModifierKey.Alternate], (ModifierKey.Alternate | ModifierKey.Control).ToList());
    }
}
