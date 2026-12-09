namespace Markwardt.ControlScript.Tests;

public sealed class X11ToolsBackendTests
{
    private readonly FakeDesktopTools tools = new();
    private readonly Mock<IX11Hotkeys> hotkeys = new();
    private readonly string wmctrl = "0x01e00003  0 2218   0    0    1920 1080 shell.Shell  host Top bar\n0x04200003  0 5030   50   100  800  600  term.Term  host Terminal\n0x03a00004  0 100   0    0    1920 1080 desk.Desk  host Desktop";

    public X11ToolsBackendTests()
    {
        hotkeys.SetupGet(item => item.IsAvailable).Returns(true);
        hotkeys.SetupGet(item => item.UnavailableReason).Returns("nope");
        tools.Responder = Respond;
    }

    private DesktopToolResult Ok(string output = "")
        => new() { ExitCode = 0, Output = output };

    private DesktopToolResult Fail(string error = "failed", int code = 1)
        => new() { ExitCode = code, Error = error };

    private DesktopToolResult Respond(string tool, IReadOnlyList<string> arguments)
    {
        string line = string.Join(' ', arguments);
        switch (tool)
        {
            case "xprop" when line == "-root _NET_SUPPORTING_WM_CHECK":
                return Ok("_NET_SUPPORTING_WM_CHECK(WINDOW): window id # 0x600001");
            case "xprop" when line == "-root _NET_ACTIVE_WINDOW":
                return Ok("_NET_ACTIVE_WINDOW(WINDOW): window id # 0x4200003");
            case "xprop" when line.StartsWith("-id 0x01e00003", StringComparison.Ordinal):
                return Ok("_NET_WM_STATE(ATOM) = _NET_WM_STATE_STICKY\nWM_CLASS(STRING) = \"shell\", \"Shell\"\n_NET_WM_WINDOW_TYPE(ATOM) = _NET_WM_WINDOW_TYPE_DOCK");
            case "xprop" when line.StartsWith("-id 0x03a00004", StringComparison.Ordinal):
                return Ok("_NET_WM_WINDOW_TYPE(ATOM) = _NET_WM_WINDOW_TYPE_DESKTOP");
            case "xprop" when line.StartsWith("-id 0x04200003", StringComparison.Ordinal) || line.StartsWith("-id 0x4200003", StringComparison.Ordinal):
                return Ok("_NET_WM_STATE(ATOM) = _NET_WM_STATE_MAXIMIZED_VERT, _NET_WM_STATE_MAXIMIZED_HORZ\nWM_CLASS(STRING) = \"terminal\", \"Term\"\n_NET_WM_WINDOW_TYPE(ATOM) = _NET_WM_WINDOW_TYPE_NORMAL");
            case "wmctrl" when line == "-lpGx":
                return Ok(wmctrl);
            case "xrandr":
                return Ok("HDMI-1 connected primary 1920x1080+0+0 (normal)");
            case "xdotool" when line == "getmouselocation --shell":
                return Ok("X=10\nY=20\nSCREEN=0\nWINDOW=0");
            default:
                return Ok();
        }
    }

    private IReadOnlyList<string> Commands
        => [.. tools.Runs.Where(run => !run.EndsWith(" WM_CLASS", StringComparison.Ordinal))];

    private async Task<X11ToolsBackend> Backend(params string[] installed)
    {
        foreach (string tool in installed)
        {
            tools.Installed.Add(tool);
        }

        X11ToolsBackend backend = new(tools, new X11OutputParser(), new DesktopKeys(), hotkeys.Object);
        await backend.Probe();
        return backend;
    }

    private Task<X11ToolsBackend> Full()
        => Backend("xprop", "wmctrl", "xdotool", "scrot", "xrandr", "xwininfo");

    [Fact]
    public async Task WithEveryToolAndAWindowManagerAllCapabilitiesExist()
    {
        X11ToolsBackend backend = await Full();
        Assert.Equal(new[] { "ControlWindows", "GlobalHotkeys", "ListWindows", "CaptureScreen", "SendInput" }.Order(), backend.Capabilities.Order());
        Assert.All(backend.Capabilities, capability => Assert.Null(backend.Reason(capability)));
    }

    [Fact]
    public async Task WithoutAWindowManagerWindowCapabilitiesAreMissing()
    {
        tools.Responder = (tool, arguments) => tool == "xprop" && string.Join(' ', arguments) == "-root _NET_SUPPORTING_WM_CHECK" ? Ok("_NET_SUPPORTING_WM_CHECK:  not found.") : Respond(tool, arguments);
        X11ToolsBackend backend = await Full();
        Assert.DoesNotContain("ListWindows", backend.Capabilities);
        Assert.DoesNotContain("ControlWindows", backend.Capabilities);
        Assert.Contains("SendInput", backend.Capabilities);
        Assert.Contains("window manager", backend.Reason("ListWindows"));
    }

    [Fact]
    public async Task AnUnreachableServerOffersNothing()
    {
        tools.Responder = (tool, _) => Fail("xprop: unable to open display");
        X11ToolsBackend backend = await Full();
        Assert.Empty(backend.Capabilities);
        Assert.Contains("cannot be reached", backend.Reason("SendInput"));
        Assert.Contains("cannot be reached", backend.Reason("CaptureScreen"));
        Assert.Contains("cannot be reached", backend.Reason("GlobalHotkeys"));
    }

    [Fact]
    public async Task WithoutXdotoolInputIsMissing()
    {
        X11ToolsBackend backend = await Backend("xprop", "wmctrl", "scrot");
        Assert.DoesNotContain("SendInput", backend.Capabilities);
        Assert.Contains("xdotool", backend.Reason("SendInput"));
    }

    [Fact]
    public async Task WithoutWmctrlWindowCapabilitiesAreMissing()
    {
        X11ToolsBackend backend = await Backend("xprop", "xdotool", "scrot");
        Assert.DoesNotContain("ListWindows", backend.Capabilities);
        Assert.DoesNotContain("ControlWindows", backend.Capabilities);
        Assert.Contains("wmctrl", backend.Reason("ControlWindows"));
    }

    [Fact]
    public async Task WithoutXpropListingNeedsItButControlDoesNot()
    {
        X11ToolsBackend backend = await Backend("wmctrl", "xdotool", "scrot");
        Assert.DoesNotContain("ListWindows", backend.Capabilities);
        Assert.Contains("xprop", backend.Reason("ListWindows"));
    }

    [Fact]
    public async Task WithoutXpropTheServerIsProbedThroughXdotool()
    {
        X11ToolsBackend backend = await Backend("xdotool", "scrot", "wmctrl");
        Assert.Contains("SendInput", backend.Capabilities);
        Assert.Contains("CaptureScreen", backend.Capabilities);
        Assert.Contains("xprop", backend.Reason("ListWindows"));
    }

    [Theory]
    [InlineData("maim")]
    [InlineData("scrot")]
    [InlineData("import")]
    public async Task AnyScreenshotToolProvidesCaptureScreen(string tool)
        => Assert.Contains("CaptureScreen", (await Backend("xprop", "xdotool", tool)).Capabilities);

    [Fact]
    public async Task WithoutAScreenshotToolCaptureScreenIsMissing()
    {
        X11ToolsBackend backend = await Backend("xprop", "xdotool", "wmctrl");
        Assert.DoesNotContain("CaptureScreen", backend.Capabilities);
        Assert.Contains("maim, scrot or import", backend.Reason("CaptureScreen"));
    }

    [Fact]
    public async Task HotkeysFollowTheKeyGrabService()
    {
        hotkeys.SetupGet(item => item.IsAvailable).Returns(false);
        X11ToolsBackend backend = await Full();
        Assert.DoesNotContain("GlobalHotkeys", backend.Capabilities);
        Assert.Contains("nope", backend.Reason("GlobalHotkeys"));
    }

    [Fact]
    public async Task ProbingAgainRebuildsTheCapabilities()
    {
        X11ToolsBackend backend = await Full();
        tools.Installed.Remove("xdotool");
        await backend.Probe();
        Assert.DoesNotContain("SendInput", backend.Capabilities);
    }

    [Fact]
    public async Task WindowsMergesTheListWithProperties()
    {
        X11ToolsBackend backend = await Full();
        IReadOnlyList<DesktopWindowInfo> windows = await backend.Windows();
        DesktopWindowInfo window = Assert.Single(windows);
        Assert.Equal("0x04200003", window.Identifier);
        Assert.Equal("Terminal", window.Title);
        Assert.Equal("Term", window.ApplicationName);
        Assert.Equal(5030, window.ProcessId);
        Assert.True(window.IsMaximized);
        Assert.False(window.IsMinimized);
        Assert.True(window.IsFocused);
        Assert.Equal((50, 100, 800, 600), (window.X, window.Y, window.Width, window.Height));
    }

    [Fact]
    public async Task DockAndDesktopWindowsAreSkipped()
        => Assert.DoesNotContain(await (await Full()).Windows(), window => window.Identifier is "0x01e00003" or "0x03a00004");

    [Fact]
    public async Task AHiddenWindowIsMinimized()
    {
        tools.Responder = (tool, arguments) => tool == "xprop" && string.Join(' ', arguments).StartsWith("-id 0x04200003", StringComparison.Ordinal) ? Ok("_NET_WM_STATE(ATOM) = _NET_WM_STATE_HIDDEN") : Respond(tool, arguments);
        X11ToolsBackend backend = await Full();
        DesktopWindowInfo window = Assert.Single(await backend.Windows());
        Assert.True(window.IsMinimized);
        Assert.False(window.IsMaximized);
        Assert.Equal("term.Term", window.ApplicationName);
    }

    [Fact]
    public async Task OnlyOneMaximizedAxisIsNotMaximized()
    {
        tools.Responder = (tool, arguments) => tool == "xprop" && string.Join(' ', arguments).StartsWith("-id 0x04200003", StringComparison.Ordinal) ? Ok("_NET_WM_STATE(ATOM) = _NET_WM_STATE_MAXIMIZED_VERT") : Respond(tool, arguments);
        Assert.False(Assert.Single(await (await Full()).Windows()).IsMaximized);
    }

    [Fact]
    public async Task WithoutAnActiveWindowNothingIsFocused()
    {
        tools.Responder = (tool, arguments) => string.Join(' ', arguments) == "-root _NET_ACTIVE_WINDOW" ? Ok("_NET_ACTIVE_WINDOW(WINDOW): window id # 0x0") : Respond(tool, arguments);
        Assert.False(Assert.Single(await (await Full()).Windows()).IsFocused);
    }

    [Fact]
    public async Task AFailingWmctrlIsAProcessError()
    {
        X11ToolsBackend backend = await Full();
        tools.Responder = (tool, _) => tool == "wmctrl" ? Fail("boom") : Ok();
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await backend.Windows());
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("boom", error.Message);
    }

    [Theory]
    [InlineData("0x04200003", "0x4200003")]
    [InlineData("0x4200003", "0x4200003")]
    [InlineData("69206019", "0x4200003")]
    public async Task IdentifiersAreNormalizedForTheTools(string given, string passed)
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Focus(given);
        Assert.Equal($"wmctrl -i -a {passed}", Commands.Single());
    }

    [Theory]
    [InlineData("")]
    [InlineData("--help")]
    [InlineData("-1")]
    [InlineData("0x0")]
    [InlineData("abc")]
    [InlineData("1; rm -rf /")]
    public async Task InvalidIdentifiersAreRejectedBeforeAnyToolRuns(string identifier)
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Close(identifier))).Error.Kind.Name);
        Assert.Empty(tools.Runs);
    }

    [Theory]
    [InlineData("Focus")]
    [InlineData("Close")]
    [InlineData("Minimize")]
    [InlineData("Maximize")]
    [InlineData("Restore")]
    [InlineData("Move")]
    public async Task ControllingAWindowThatDoesNotExistIsNotFoundAndRunsNoCommand(string action)
    {
        X11ToolsBackend backend = await Full();
        tools.Responder = (tool, arguments) => tool == "xprop" && arguments.Contains("0x999") ? Fail("xprop: error: X Error of failed request:  BadWindow (invalid Window parameter)") : Respond(tool, arguments);
        tools.Runs.Clear();
        ValueTask call = action switch
        {
            "Focus" => backend.Focus("0x999"),
            "Close" => backend.Close("0x999"),
            "Minimize" => backend.Minimize("0x999"),
            "Maximize" => backend.Maximize("0x999"),
            "Restore" => backend.Restore("0x999"),
            _ => backend.Move("0x999", 1, 2, null, null),
        };
        Assert.Equal("NotFoundError", (await Assert.ThrowsAsync<ScriptException>(async () => await call)).Error.Kind.Name);
        Assert.DoesNotContain(tools.Runs, run => run.StartsWith("wmctrl", StringComparison.Ordinal) || run.StartsWith("xdotool", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WithoutXpropNoExistenceCheckIsMade()
    {
        X11ToolsBackend backend = await Backend("wmctrl", "xdotool", "scrot");
        tools.Runs.Clear();
        await backend.Close("0x1");
        Assert.Equal("wmctrl -i -c 0x1", tools.Runs.Single());
    }

    [Fact]
    public async Task CloseUsesWmctrl()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Close("0x4200003");
        Assert.Equal("wmctrl -i -c 0x4200003", Commands.Single());
    }

    [Fact]
    public async Task MinimizeUsesXdotool()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Minimize("0x4200003");
        Assert.Equal("xdotool windowminimize 0x4200003", Commands.Single());
    }

    [Fact]
    public async Task MinimizeWithoutXdotoolIsUnsupported()
    {
        X11ToolsBackend backend = await Backend("xprop", "wmctrl");
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await backend.Minimize("0x1"));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task MaximizeAddsBothStates()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Maximize("0x4200003");
        Assert.Equal("wmctrl -i -r 0x4200003 -b add,maximized_vert,maximized_horz", Commands.Single());
    }

    [Fact]
    public async Task RestoreRemovesMaximizationWhenMaximized()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Restore("0x4200003");
        Assert.Contains("wmctrl -i -r 0x4200003 -b remove,maximized_vert,maximized_horz", tools.Runs);
        Assert.DoesNotContain("wmctrl -i -a 0x4200003", tools.Runs);
    }

    [Fact]
    public async Task RestoreActivatesAMinimizedWindow()
    {
        tools.Responder = (tool, arguments) => tool == "xprop" && string.Join(' ', arguments).StartsWith("-id 0x4200003", StringComparison.Ordinal) ? Ok("_NET_WM_STATE(ATOM) = _NET_WM_STATE_HIDDEN") : Respond(tool, arguments);
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Restore("0x4200003");
        Assert.Contains("wmctrl -i -a 0x4200003", tools.Runs);
        Assert.DoesNotContain(tools.Runs, run => run.Contains("remove,", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RestoreOfANormalWindowDoesNothing()
    {
        tools.Responder = (tool, arguments) => tool == "xprop" && string.Join(' ', arguments).StartsWith("-id 0x4200003", StringComparison.Ordinal) ? Ok("_NET_WM_STATE:  not found.") : Respond(tool, arguments);
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Restore("0x4200003");
        Assert.DoesNotContain(tools.Runs, run => run.StartsWith("wmctrl", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MoveUnmaximizesThenSetsTheGeometry()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Move("0x4200003", 10, -20, 640, 480);
        Assert.Equal(["wmctrl -i -r 0x4200003 -b remove,maximized_vert,maximized_horz", "wmctrl -i -r 0x4200003 -e 0,10,-20,640,480"], Commands);
    }

    [Fact]
    public async Task MoveWithoutASizeKeepsTheSize()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.Move("0x4200003", 1, 2, null, null);
        Assert.Equal("wmctrl -i -r 0x4200003 -e 0,1,2,-1,-1", Commands[^1]);
    }

    [Theory]
    [InlineData("Cannot find window", "NotFoundError")]
    [InlineData("X Error of failed request:  BadWindow (invalid Window parameter)", "NotFoundError")]
    [InlineData("something else", "ProcessError")]
    public async Task ToolFailuresAreMapped(string error, string kind)
    {
        X11ToolsBackend backend = await Full();
        tools.Responder = (_, _) => Fail(error);
        Assert.Equal(kind, (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Focus("0x1"))).Error.Kind.Name);
    }

    [Theory]
    [InlineData("S", "Control", "xdotool key --clearmodifiers ctrl+s")]
    [InlineData("Space", "Control,Alternate", "xdotool key --clearmodifiers ctrl+alt+space")]
    [InlineData("F5", "", "xdotool key --clearmodifiers F5")]
    [InlineData("PageDown", "Shift", "xdotool key --clearmodifiers shift+Next")]
    public async Task SendKeyBuildsAChord(string key, string modifiers, string expected)
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.SendKey(key, modifiers.Length == 0 ? [] : modifiers.Split(','));
        Assert.Equal(expected, tools.Runs.Single());
    }

    [Fact]
    public async Task SendKeyRejectsAnUnknownKey()
    {
        X11ToolsBackend backend = await Full();
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.SendKey("Bogus", []));
    }

    [Fact]
    public async Task TypeTextPassesTheTextAfterADoubleDash()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.TypeText("-hello world");
        Assert.Equal("xdotool type --clearmodifiers --delay 8 -- -hello world", tools.Runs.Single());
    }

    [Fact]
    public async Task LongTextIsTypedInChunks()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.TypeText(new string('a', 1000));
        Assert.Equal(3, tools.Runs.Count);
        Assert.All(tools.Runs, run => Assert.StartsWith("xdotool type", run, StringComparison.Ordinal));
    }

    [Fact]
    public async Task EmptyTextTypesNothing()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.TypeText(string.Empty);
        Assert.Empty(tools.Runs);
    }

    [Fact]
    public async Task MovePointerUsesMousemove()
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.MovePointer(-5, 300);
        Assert.Equal("xdotool mousemove -5 300", tools.Runs.Single());
    }

    [Theory]
    [InlineData("Left", 1, "1")]
    [InlineData("Middle", 2, "2")]
    [InlineData("Right", 3, "3")]
    public async Task ClickPointerMapsButtons(string button, int count, string code)
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.ClickPointer(button, count);
        Assert.Equal($"xdotool click --repeat {count} --delay 40 {code}", tools.Runs.Single());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(100, 20)]
    public async Task ClickCountsAreClamped(int count, int expected)
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.ClickPointer("Left", count);
        Assert.Contains($"--repeat {expected} ", tools.Runs.Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClickPointerRejectsAnUnknownButton()
    {
        X11ToolsBackend backend = await Full();
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.ClickPointer("Back", 1));
    }

    [Theory]
    [InlineData(0, 3, new[] { "xdotool click --repeat 3 5" })]
    [InlineData(0, -2, new[] { "xdotool click --repeat 2 4" })]
    [InlineData(4, 0, new[] { "xdotool click --repeat 4 7" })]
    [InlineData(-1, 0, new[] { "xdotool click --repeat 1 6" })]
    [InlineData(1, 1, new[] { "xdotool click --repeat 1 5", "xdotool click --repeat 1 7" })]
    [InlineData(0, 0, new string[0])]
    [InlineData(0, 5000, new[] { "xdotool click --repeat 200 5" })]
    public async Task ScrollUsesTheWheelButtons(int deltaX, int deltaY, string[] expected)
    {
        X11ToolsBackend backend = await Full();
        tools.Runs.Clear();
        await backend.ScrollPointer(deltaX, deltaY);
        Assert.Equal(expected, tools.Runs);
    }

    [Fact]
    public async Task PointerPositionIsParsed()
        => Assert.Equal(new DesktopPoint(10, 20), await (await Full()).PointerPosition());

    [Fact]
    public async Task APointerPositionThatCannotBeReadIsAProcessError()
    {
        X11ToolsBackend backend = await Full();
        tools.Responder = (_, _) => Ok("garbage");
        Assert.Equal("ProcessError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.PointerPosition())).Error.Kind.Name);
    }

    [Fact]
    public async Task InputFailuresAreProcessErrors()
    {
        X11ToolsBackend backend = await Full();
        tools.Responder = (_, _) => Fail("no display");
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await backend.TypeText("x"));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("no display", error.Message);
    }

    [Fact]
    public async Task DisplaysComeFromXrandr()
    {
        DesktopDisplayInfo display = Assert.Single(await (await Full()).Displays());
        Assert.Equal("HDMI-1", display.Name);
    }

    [Fact]
    public async Task DisplaysFallBackToXwininfo()
    {
        tools.Responder = (tool, _) => tool == "xrandr" ? Fail() : tool == "xwininfo" ? Ok("  Width: 800\n  Height: 600") : Ok();
        DesktopDisplayInfo display = Assert.Single(await (await Full()).Displays());
        Assert.Equal((800, 600), (display.Width, display.Height));
    }

    [Fact]
    public async Task NoDisplayToolsGiveNoDisplays()
        => Assert.Empty(await (await Backend("xprop")).Displays());

    [Fact]
    public async Task HotkeysAreGrabbedWithTheKeysymAndMask()
    {
        hotkeys.Setup(item => item.Register("space", 12u, It.IsAny<Func<ValueTask>>(), It.IsAny<CancellationToken>())).ReturnsAsync(Mock.Of<IAsyncDisposable>());
        X11ToolsBackend backend = await Full();
        await backend.RegisterHotkey("Space", ["Control", "Alternate"], () => ValueTask.CompletedTask);
        hotkeys.Verify(item => item.Register("space", 12u, It.IsAny<Func<ValueTask>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HotkeysRejectUnknownKeysBeforeGrabbing()
    {
        X11ToolsBackend backend = await Full();
        await Assert.ThrowsAsync<ScriptException>(async () => await backend.RegisterHotkey("Bogus", ["Control"], () => ValueTask.CompletedTask));
        hotkeys.Verify(item => item.Register(It.IsAny<string>(), It.IsAny<uint>(), It.IsAny<Func<ValueTask>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ScreenshotWithoutAToolIsUnsupported()
    {
        X11ToolsBackend backend = await Backend("xprop", "xdotool");
        Assert.Equal("UnsupportedError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Screenshot(new DesktopCaptureRequest()))).Error.Kind.Name);
    }

    private async Task<(string Tool, string Line, string File)> Capture(string tool, DesktopCaptureRequest request)
    {
        X11ToolsBackend backend = await Backend("xprop", "wmctrl", "xdotool", "xrandr", tool);
        tools.Runs.Clear();
        string created = string.Empty;
        Func<string, IReadOnlyList<string>, DesktopToolResult> inner = tools.Responder;
        tools.Responder = (name, arguments) =>
        {
            if (name == tool)
            {
                created = arguments[^1];
                File.WriteAllText(created, "png");
                return Ok();
            }

            return inner(name, arguments);
        };
        string file = await backend.Screenshot(request);
        File.Delete(file);
        return (tool, tools.Runs.Single(run => run.StartsWith(tool, StringComparison.Ordinal)), Path.GetFileName(created));
    }

    [Theory]
    [InlineData("maim", "maim ")]
    [InlineData("scrot", "scrot ")]
    [InlineData("import", "import -window root ")]
    public async Task AFullScreenshotNeedsNoGeometry(string tool, string prefix)
    {
        (_, string line, string file) = await Capture(tool, new DesktopCaptureRequest());
        Assert.StartsWith(prefix, line, StringComparison.Ordinal);
        Assert.EndsWith(file, line, StringComparison.Ordinal);
        Assert.StartsWith("ctrl-shot-", file, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("maim", "-g 200x100+30+40 ")]
    [InlineData("scrot", "-a 30,40,200,100 ")]
    [InlineData("import", "-window root -crop 200x100+30+40 +repage ")]
    public async Task ARegionIsPassedInTheToolsOwnSyntax(string tool, string expected)
    {
        (_, string line, _) = await Capture(tool, new DesktopCaptureRequest { X = 30, Y = 40, Width = 200, Height = 100 });
        Assert.Contains(expected, line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AWindowIsCapturedThroughItsGeometry()
    {
        (_, string line, _) = await Capture("scrot", new DesktopCaptureRequest { Window = "0x4200003" });
        Assert.Contains("-a 50,100,800,600 ", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARegionInsideAWindowIsRelativeToTheWindow()
    {
        (_, string line, _) = await Capture("scrot", new DesktopCaptureRequest { Window = "0x4200003", X = 10, Y = 20, Width = 100, Height = 50 });
        Assert.Contains("-a 60,120,100,50 ", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARegionLargerThanTheWindowIsClamped()
    {
        (_, string line, _) = await Capture("scrot", new DesktopCaptureRequest { Window = "0x4200003", X = 700, Y = 500, Width = 500, Height = 500 });
        Assert.Contains("-a 750,600,100,100 ", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARegionWithoutASizeRunsToTheEdgeOfTheDesktop()
    {
        (_, string line, _) = await Capture("scrot", new DesktopCaptureRequest { X = 1000, Y = 80 });
        Assert.Contains("-a 1000,80,920,1000 ", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANegativeOriginIsWrittenWithASignForGeometryStrings()
    {
        tools.Responder = (tool, arguments) => tool == "xrandr" ? Ok("L connected 1000x800+-500+-100 (x)") : Respond(tool, arguments);
        (_, string line, _) = await Capture("maim", new DesktopCaptureRequest { X = 0, Y = 0, Width = 10, Height = 10 });
        Assert.Contains("-g 10x10-500-100 ", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEmptyRegionIsAValueError()
    {
        X11ToolsBackend backend = await Backend("xprop", "xdotool", "xrandr", "scrot");
        Assert.Equal("ValueError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Screenshot(new DesktopCaptureRequest { X = 5000, Width = 10, Height = 10 }))).Error.Kind.Name);
    }

    [Fact]
    public async Task AnUnknownWindowIsNotFound()
    {
        X11ToolsBackend backend = await Full();
        Assert.Equal("NotFoundError", (await Assert.ThrowsAsync<ScriptException>(async () => await backend.Screenshot(new DesktopCaptureRequest { Window = "0x999" }))).Error.Kind.Name);
    }

    [Fact]
    public async Task AFailingScreenshotToolIsAProcessErrorAndLeavesNoFile()
    {
        X11ToolsBackend backend = await Full();
        tools.Responder = (tool, _) => tool == "scrot" ? Fail("scrot: boom") : Ok();
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await backend.Screenshot(new DesktopCaptureRequest()));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("boom", error.Message);
    }

    [Fact]
    public async Task ScreenshotPrefersMaimThenScrotThenImport()
    {
        (string tool, _, _) = await Capture("maim", new DesktopCaptureRequest());
        Assert.Equal("maim", tool);
        X11ToolsBackend backend = await Backend("xprop", "xdotool", "maim", "scrot", "import");
        string created = string.Empty;
        tools.Responder = (name, arguments) =>
        {
            if (name is "maim" or "scrot" or "import")
            {
                created = name;
                File.WriteAllText(arguments[^1], "png");
            }

            return Ok();
        };
        File.Delete(await backend.Screenshot(new DesktopCaptureRequest()));
        Assert.Equal("maim", created);
    }
}
