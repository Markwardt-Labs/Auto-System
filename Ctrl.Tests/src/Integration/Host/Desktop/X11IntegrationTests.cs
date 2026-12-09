namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Integration")]
[Collection("Serial")]
[Trait("Category", "Slow")]
public sealed class X11IntegrationTests : IDisposable
{
    private readonly VirtualX11 x11 = new();
    private readonly List<IAsyncDisposable> disposables = [];
    private readonly Mock<IX11Hotkeys> noHotkeys = new();

    public void Dispose()
    {
        foreach (IAsyncDisposable disposable in disposables)
        {
            disposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        x11.Dispose();
    }

    private async Task<X11ToolsBackend> Backend(bool windowManager)
    {
        Assert.True(x11.IsAvailable);
        if (windowManager)
        {
            Assert.True(await x11.StartWindowManager());
        }

        X11Hotkeys hotkeys = new(x11.Display);
        disposables.Add(hotkeys);
        X11ToolsBackend backend = new(x11.Tools(), new X11OutputParser(), new DesktopKeys(), hotkeys);
        await backend.Probe();
        return backend;
    }

    private async Task<(X11ToolsBackend Backend, Process Window, DesktopWindowInfo Info)> WithWindow(string title = "Probe Window")
    {
        X11ToolsBackend backend = await Backend(true);
        Process window = x11.Spawn("xmessage", "-title", title, "-geometry", "320x140+60+80", "hello");
        Assert.True(await x11.WaitForWindow(title));
        DesktopWindowInfo info = (await backend.Windows()).Single(candidate => candidate.Title == title);
        return (backend, window, info);
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot")]
    public async Task WithoutAWindowManagerOnlyInputAndCaptureExist()
    {
        X11ToolsBackend backend = await Backend(false);
        Assert.Contains("SendInput", backend.Capabilities);
        Assert.Contains("CaptureScreen", backend.Capabilities);
        Assert.Contains("GlobalHotkeys", backend.Capabilities);
        Assert.DoesNotContain("ListWindows", backend.Capabilities);
        Assert.DoesNotContain("ControlWindows", backend.Capabilities);
        Assert.Contains("window manager", backend.Reason("ListWindows"));
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox")]
    public async Task WithAWindowManagerEveryCapabilityExists()
    {
        X11ToolsBackend backend = await Backend(true);
        Assert.Equal(new[] { "ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys" }.Order(), backend.Capabilities.Order());
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot")]
    public async Task DisplaysReportTheScreen()
    {
        X11ToolsBackend backend = await Backend(false);
        IReadOnlyList<DesktopDisplayInfo> displays = await backend.Displays();
        DesktopDisplayInfo display = Assert.Single(displays);
        Assert.Equal((1024, 768, 0, 0), (display.Width, display.Height, display.X, display.Y));
        Assert.True(display.IsPrimary);
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "xmessage")]
    public async Task ThePointerMovesAndIsReadBack()
    {
        X11ToolsBackend backend = await Backend(false);
        Assert.True(await x11.SpawnPlainWindow());
        await backend.MovePointer(123, 234);
        Assert.Equal(new DesktopPoint(123, 234), await backend.PointerPosition());
        await backend.MovePointer(5, 6);
        Assert.Equal(new DesktopPoint(5, 6), await backend.PointerPosition());
    }

    [ToolFact("Xvfb", "xdotool", "xprop")]
    public async Task ClickingAndScrollingSucceed()
    {
        X11ToolsBackend backend = await Backend(false);
        await backend.MovePointer(50, 50);
        await backend.ClickPointer("Left", 2);
        await backend.ClickPointer("Right", 1);
        await backend.ClickPointer("Middle", 1);
        await backend.ScrollPointer(1, -2);
        await backend.TypeText("hello world");
        await backend.SendKey("A", ["Control", "Shift"]);
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "scrot")]
    public async Task AFullScreenshotIsAPngTheSizeOfTheScreen()
    {
        X11ToolsBackend backend = await Backend(false);
        string file = await backend.Screenshot(new DesktopCaptureRequest());
        try
        {
            using SKBitmap bitmap = SKBitmap.Decode(file);
            Assert.Equal((1024, 768), (bitmap.Width, bitmap.Height));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "scrot")]
    public async Task ARegionScreenshotHasTheRequestedSize()
    {
        X11ToolsBackend backend = await Backend(false);
        string file = await backend.Screenshot(new DesktopCaptureRequest { X = 100, Y = 50, Width = 200, Height = 120 });
        try
        {
            using SKBitmap bitmap = SKBitmap.Decode(file);
            Assert.Equal((200, 120), (bitmap.Width, bitmap.Height));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task AWindowScreenshotHasTheWindowSize()
    {
        (X11ToolsBackend backend, _, DesktopWindowInfo info) = await WithWindow();
        string file = await backend.Screenshot(new DesktopCaptureRequest { Window = info.Identifier });
        try
        {
            using SKBitmap bitmap = SKBitmap.Decode(file);
            Assert.Equal((info.Width, info.Height), (bitmap.Width, bitmap.Height));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task WindowsListsAnApplicationWindow()
    {
        (_, _, DesktopWindowInfo info) = await WithWindow();
        Assert.Equal("Probe Window", info.Title);
        Assert.Equal("Xmessage", info.ApplicationName);
        Assert.StartsWith("0x", info.Identifier, StringComparison.Ordinal);
        Assert.Equal((320, 140), (info.Width, info.Height));
        Assert.False(info.IsMinimized);
        Assert.False(info.IsMaximized);
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task MaximizeAndRestoreChangeTheState()
    {
        (X11ToolsBackend backend, _, DesktopWindowInfo info) = await WithWindow();
        await backend.Maximize(info.Identifier);
        Assert.True(await Eventually(backend, info.Identifier, window => window.IsMaximized));
        await backend.Restore(info.Identifier);
        Assert.True(await Eventually(backend, info.Identifier, window => !window.IsMaximized));
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task MinimizeAndRestoreChangeTheState()
    {
        (X11ToolsBackend backend, _, DesktopWindowInfo info) = await WithWindow();
        await backend.Minimize(info.Identifier);
        Assert.True(await Eventually(backend, info.Identifier, window => window.IsMinimized));
        await backend.Restore(info.Identifier);
        Assert.True(await Eventually(backend, info.Identifier, window => !window.IsMinimized));
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task FocusMakesTheWindowTheActiveOne()
    {
        (X11ToolsBackend backend, _, DesktopWindowInfo info) = await WithWindow();
        await backend.Focus(info.Identifier);
        Assert.True(await Eventually(backend, info.Identifier, window => window.IsFocused));
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task MoveAndResizeChangeTheGeometry()
    {
        (X11ToolsBackend backend, _, DesktopWindowInfo info) = await WithWindow();
        await backend.Move(info.Identifier, 200, 150, 400, 220);
        Assert.True(await Eventually(backend, info.Identifier, window => window.Width == 400 && window.Height == 220));
        DesktopWindowInfo moved = (await backend.Windows()).Single(window => window.Identifier == info.Identifier);
        Assert.InRange(moved.X, 190, 260);
        Assert.InRange(moved.Y, 140, 220);
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task CloseEndsTheApplication()
    {
        (X11ToolsBackend backend, Process window, DesktopWindowInfo info) = await WithWindow();
        await backend.Close(info.Identifier);
        Assert.True(window.WaitForExit(10000));
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task AnUnknownWindowIsNotFound()
    {
        X11ToolsBackend backend = await Backend(true);
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await backend.Screenshot(new DesktopCaptureRequest { Window = "0x7fffff" }));
        Assert.Equal("NotFoundError", error.Error.Kind.Name);
    }

    [ToolFact("Xvfb", "xdotool", "xprop", "wmctrl", "scrot", "openbox", "xmessage")]
    public async Task ControllingAWindowThatIsGoneIsNotFound()
    {
        X11ToolsBackend backend = await Backend(true);
        Assert.Equal("NotFoundError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Close("0x7fffff"))).Error.Kind.Name);
        Assert.Equal("NotFoundError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Focus("0x7fffff"))).Error.Kind.Name);
        Assert.Equal("NotFoundError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Maximize("0x7fffff"))).Error.Kind.Name);
    }

    [ToolFact("Xvfb", "xdotool", "xprop")]
    public async Task AGlobalHotkeyFiresWhenTheKeyIsPressed()
    {
        X11ToolsBackend backend = await Backend(false);
        TaskCompletionSource pressed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IAsyncDisposable registration = await backend.RegisterHotkey("Space", ["Control", "Alternate"], () =>
        {
            pressed.TrySetResult();
            return ValueTask.CompletedTask;
        });
        disposables.Add(registration);
        await backend.SendKey("Space", ["Control", "Alternate"]);
        await pressed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [ToolFact("Xvfb", "xdotool", "xprop")]
    public async Task AHotkeyIgnoresLockKeys()
    {
        X11ToolsBackend backend = await Backend(false);
        TaskCompletionSource pressed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        disposables.Add(await backend.RegisterHotkey("F10", ["Control"], () =>
        {
            pressed.TrySetResult();
            return ValueTask.CompletedTask;
        }));
        DesktopTools tools = x11.Tools();
        await tools.Run("xdotool", ["key", "Num_Lock"]);
        await tools.Run("xdotool", ["key", "Caps_Lock"]);
        await tools.Run("xdotool", ["key", "ctrl+F10"]);
        await pressed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await tools.Run("xdotool", ["key", "Num_Lock"]);
        await tools.Run("xdotool", ["key", "Caps_Lock"]);
    }

    [ToolFact("Xvfb", "xdotool", "xprop")]
    public async Task AHotkeyOnlyFiresForItsOwnModifiers()
    {
        X11ToolsBackend backend = await Backend(false);
        int count = 0;
        disposables.Add(await backend.RegisterHotkey("F11", ["Control"], () =>
        {
            Interlocked.Increment(ref count);
            return ValueTask.CompletedTask;
        }));
        DesktopTools tools = x11.Tools();
        await tools.Run("xdotool", ["key", "F11"]);
        await tools.Run("xdotool", ["key", "alt+F11"]);
        await tools.Run("xdotool", ["key", "ctrl+shift+F11"]);
        await Task.Delay(300);
        Assert.Equal(0, Volatile.Read(ref count));
        await tools.Run("xdotool", ["key", "ctrl+F11"]);
        for (int attempt = 0; attempt < 50 && Volatile.Read(ref count) == 0; attempt++)
        {
            await Task.Delay(100);
        }

        Assert.Equal(1, Volatile.Read(ref count));
    }

    [ToolFact("Xvfb", "xdotool", "xprop")]
    public async Task UnregisteringStopsTheCallbackAndFreesTheKey()
    {
        X11ToolsBackend backend = await Backend(false);
        int count = 0;
        IAsyncDisposable registration = await backend.RegisterHotkey("F8", ["Control"], () =>
        {
            Interlocked.Increment(ref count);
            return ValueTask.CompletedTask;
        });
        DesktopTools tools = x11.Tools();
        await tools.Run("xdotool", ["key", "ctrl+F8"]);
        for (int attempt = 0; attempt < 50 && Volatile.Read(ref count) == 0; attempt++)
        {
            await Task.Delay(100);
        }

        Assert.Equal(1, Volatile.Read(ref count));
        await registration.DisposeAsync();
        await tools.Run("xdotool", ["key", "ctrl+F8"]);
        await Task.Delay(400);
        Assert.Equal(1, Volatile.Read(ref count));
        X11Hotkeys other = new(x11.Display);
        disposables.Add(other);
        disposables.Add(await other.Register("F8", 4, () => ValueTask.CompletedTask));
    }

    [ToolFact("Xvfb", "xdotool", "xprop")]
    public async Task ACombinationHeldByAnotherClientIsUnsupported()
    {
        X11Hotkeys first = new(x11.Display);
        X11Hotkeys second = new(x11.Display);
        disposables.Add(first);
        disposables.Add(second);
        disposables.Add(await first.Register("F7", 4, () => ValueTask.CompletedTask));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await second.Register("F7", 4, () => ValueTask.CompletedTask));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Contains("already uses it", error.Message);
        Assert.Contains("GlobalHotkeys", error.Message);
    }

    [ToolFact("Xvfb")]
    public async Task AnUnknownKeysymIsAValueError()
    {
        X11Hotkeys hotkeys = new(x11.Display);
        disposables.Add(hotkeys);
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await hotkeys.Register("NoSuchKeysymName", 4, () => ValueTask.CompletedTask));
        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task HotkeysWithoutADisplayAreUnavailable()
    {
        X11Hotkeys hotkeys = new(null);
        Assert.False(hotkeys.IsAvailable);
        Assert.Contains("no X display", hotkeys.UnavailableReason);
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await hotkeys.Register("F1", 0, () => ValueTask.CompletedTask));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
    }

    [Fact]
    public void HotkeysWithAnUnreachableDisplayAreUnavailable()
    {
        X11Hotkeys hotkeys = new(":59999");
        Assert.False(hotkeys.IsAvailable);
        Assert.Contains("59999", hotkeys.UnavailableReason);
    }

    [ToolFact("Xvfb")]
    public void HotkeysAreAvailableOnAReachableDisplay()
    {
        X11Hotkeys hotkeys = new(x11.Display);
        Assert.True(hotkeys.IsAvailable);
        Assert.Null(hotkeys.UnavailableReason);
    }

    private async Task<bool> Eventually(X11ToolsBackend backend, string identifier, Func<DesktopWindowInfo, bool> condition)
    {
        for (int attempt = 0; attempt < 60; attempt++)
        {
            IReadOnlyList<DesktopWindowInfo> windows = await backend.Windows();
            if (windows.FirstOrDefault(window => window.Identifier == identifier) is { } found && condition(found))
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }
}
