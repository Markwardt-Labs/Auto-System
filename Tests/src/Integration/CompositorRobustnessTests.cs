namespace Markwardt.AutoSystem.Tests;

/// <summary>What the compositor must survive and clean up after: killed clients, locking in the middle of an action, hostile control messages.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorRobustnessTests
{
    private static readonly string floating = "default_maximize = false";

    private static async Task Chord(CompositorHarness harness, string modifier, string key)
    {
        await harness.Client.InjectKey(modifier, "press");
        await harness.Client.InjectKey(key);
        await harness.Client.InjectKey(modifier, "release");
    }

    private static async Task<PngImage> Shoot(CompositorHarness harness)
    {
        await harness.Client.Screenshot("/run/autosys/shot.png", "HEADLESS-1");
        return PngImage.Load(Path.Combine(harness.RunDirectory, "shot.png"));
    }

    private static async Task Until(Func<Task<bool>> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The expected state did not come.");
            await Task.Delay(50);
        }
    }

    private static async Task<(CompositorClientOutput Output, WindowInfo Window)> Open(CompositorHarness harness, string appId, params string[] arguments)
    {
        System.Diagnostics.Process client = harness.StartClient(["--app-id", appId, "--title", "T", .. arguments]);
        CompositorClientOutput output = new(client);
        WindowInfo window = await harness.WaitForWindow(w => w.AppId == appId);
        return (output, window);
    }

    private static async Task<string> TitleBar(CompositorHarness harness, WindowInfo window)
        => (await Shoot(harness)).Pixel(window.X + (window.Width / 2), window.Y - 14);

    [CompositorFact]
    public async Task AClientAskingForADecorationBeforeItsFirstCommitIsToldTheMode()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating);
        (CompositorClientOutput output, _) = await Open(harness, "test.decorated", "--decoration", "client");

        await output.WaitFor("DECORATION server");
    }

    private static async Task<JsonObject> Event(CompositorRawClient events, string name)
    {
        JsonObject? result = await events.NextEvent(name);
        Assert.NotNull(result);
        return result;
    }

    private static Socket Dial(CompositorHarness harness, string name = "auto-system.sock")
    {
        Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) { ReceiveTimeout = 10000, SendTimeout = 10000 };
        socket.Connect(new UnixDomainSocketEndPoint(Path.Combine(harness.RunDirectory, name)));
        return socket;
    }

    private static void Write(Socket socket, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        int sent = 0;
        while (sent < bytes.Length)
        {
            sent += socket.Send(bytes.AsSpan(sent));
        }
    }

    private static bool Closed(Socket socket)
    {
        byte[] buffer = new byte[65536];
        try
        {
            while (socket.Receive(buffer) > 0)
            {
            }

            return true;
        }
        catch (SocketException exception)
        {
            return exception.SocketErrorCode == SocketError.ConnectionReset;
        }
    }

    [CompositorFact]
    public async Task AKilledClientLeavesNoTitleBarBehind()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating);
        (_, WindowInfo window) = await Open(harness, "test.killed", "--decoration", "server");
        await Until(async () => await TitleBar(harness, window) == "3C3C3C");

        await Chord(harness, "alt", "f4");
        await harness.Client.InjectKey("enter");
        await Until(async () => (await harness.Client.ListWindows()).Count == 0);

        Assert.Equal("1E1E1E", await TitleBar(harness, window));
        await harness.Client.InjectMotion(window.X + (window.Width / 2), window.Y - 14);
        await harness.Client.InjectButton();
        Assert.Empty(await harness.Client.ListWindows());
    }

    [CompositorFact]
    public async Task AnUnmappedWindowLosesItsTitleBar()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating);
        (CompositorClientOutput output, WindowInfo window) = await Open(harness, "test.unmapped", "--decoration", "server", "--unmap-on-key");
        await Until(async () => await TitleBar(harness, window) == "3C3C3C");

        await output.WaitFor("KEYBOARD_ENTER");
        await harness.Client.InjectKey("a");
        await output.WaitFor("UNMAPPED");

        await Until(async () => (await harness.Client.ListWindows()).Count == 0);
        Assert.Equal("1E1E1E", await TitleBar(harness, window));
    }

    [CompositorFact]
    public async Task LockingWithSuperHeldLeavesNoSuperBehind()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        (CompositorClientOutput output, _) = await Open(harness, "test.super");
        await output.WaitFor("KEYBOARD_ENTER");

        await Chord(harness, "super", "l");
        Assert.True(await harness.Client.IsLocked());
        await harness.Client.InjectKey("x");
        Assert.False(await harness.Client.IsLocked());

        await harness.Client.InjectKey("l");
        await harness.Client.InjectKey("d");

        await output.WaitFor("KEY 38 pressed");
        await output.WaitFor("KEY 32 pressed");
        Assert.False(await harness.Client.IsLocked());
        Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
    }

    [CompositorFact]
    public async Task LockingEndsAWindowMoveAndARegionSelection()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating);
        (_, WindowInfo window) = await Open(harness, "test.grab", "--decoration", "server");
        await using CompositorRawClient events = CompositorRawClient.Connect(harness);
        await events.Ok("subscribe");

        await harness.Client.InjectMotion(window.X + 40, window.Y - 14);
        await harness.Client.InjectButton("left", "press");
        await harness.Client.Lock();
        await harness.Client.InjectButton("left", "release");
        await harness.Client.InjectKey("x");
        await harness.Client.InjectMotion(900, 600);
        WindowInfo after = await harness.Get(window.Id);
        Assert.Equal((window.X, window.Y), (after.X, after.Y));

        await events.Ok("select_region");
        await harness.Client.Lock();
        Assert.True((await Event(events, "region"))["cancelled"]!.GetValue<bool>());
    }

    [CompositorFact]
    public async Task SpeechEndsWhenTheHeldSuperTurnsIntoASwitcherOrALock()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "voice_hold_ms = 100");
        await Open(harness, "test.voice");
        await using CompositorRawClient events = CompositorRawClient.Connect(harness);
        await events.Ok("subscribe");

        await harness.Client.InjectKey("super", "press");
        Assert.Equal("started", (await Event(events, "voice"))["state"]!.GetValue<string>());
        await harness.Client.InjectKey("tab");
        await harness.Client.InjectKey("super", "release");
        Assert.Equal("cancelled", (await Event(events, "voice"))["state"]!.GetValue<string>());

        await harness.Client.InjectKey("super", "press");
        Assert.Equal("started", (await Event(events, "voice"))["state"]!.GetValue<string>());
        await harness.Client.Lock();
        Assert.Equal("cancelled", (await Event(events, "voice"))["state"]!.GetValue<string>());
    }

    [CompositorFact]
    public async Task BackspaceRemovesAWholeCharacterAndALongPasswordCanBeTyped()
    {
        await using CompositorHarness harness = new();
        string data = Path.Combine(harness.RunDirectory, "data");
        Directory.CreateDirectory(data);
        string password = new('a', 200);
        await new LockPassword(Path.Combine(data, "lock"), 1000).Set(password);
        await harness.Start("1280x720", "xkb_layout = de");

        // The apostrophe key of the German layout types a two byte letter.
        await harness.Client.InjectKey("apostrophe");
        await harness.Client.InjectKey("backspace");
        foreach (char key in password)
        {
            await harness.Client.InjectKey(key.ToString());
        }

        await harness.Client.InjectKey("enter");

        Assert.False(await harness.Client.IsLocked());
    }

    [CompositorFact]
    public async Task AnOverlongLineDropsItsSender()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");

        foreach ((string name, int length) in new[] { ("auto-system.sock", 2_000_000), ("notify.sock", 200_000) })
        {
            using Socket socket = Dial(harness, name);
            try
            {
                Write(socket, new string('x', length));
            }
            catch (SocketException)
            {
            }

            Assert.True(Closed(socket));
        }

        Assert.Equal(DesktopMode.Control, await harness.Client.GetMode());
    }

    [CompositorFact]
    public async Task LongMessagesFromASenderThatClosesAtOnceAreAllHandled()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");

        using (Socket socket = Dial(harness))
        {
            Write(socket, $"{{\"cmd\":\"set_mode\",\"mode\":\"desktop\",\"pad\":\"{new string('x', 60_000)}\"}}\n{{\"cmd\":\"open_query\"}}\n");
        }

        await Until(async () => await harness.Client.IsQueryOpen());
        Assert.Equal(DesktopMode.Desktop, await harness.Client.GetMode());
    }

    [CompositorFact]
    public async Task ASubscriberThatStopsListeningDuringItsOwnCommandDoesNoHarm()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");

        using Socket socket = Dial(harness);
        Write(socket, "{\"cmd\":\"subscribe\"}\n");
        byte[] reply = new byte[256];
        Assert.True(socket.Receive(reply) > 0);
        socket.Shutdown(SocketShutdown.Receive);
        Write(socket, "{\"cmd\":\"open_query\"}\n{\"cmd\":\"set_mode\",\"mode\":\"desktop\"}\n");

        await Until(async () => await harness.Client.GetMode() == DesktopMode.Desktop);
    }

    [CompositorFact]
    public async Task ASubscriberThatNeverReadsIsDropped()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        using Socket socket = Dial(harness);
        Write(socket, "{\"cmd\":\"subscribe\"}\n");

        for (int i = 0; i < 4000; i++)
        {
            await harness.Client.OpenQuery();
            await harness.Client.CloseQuery();
        }

        Assert.True(Closed(socket));
    }

    [CompositorFact]
    public async Task AnAbsurdSizeIsClamped()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating);
        (_, WindowInfo window) = await Open(harness, "test.huge", "--decoration", "server");

        await harness.Client.Resize(window.Id, 100_000, 200);
        await Until(async () => (await harness.Get(window.Id)).Width == 16384);
        await harness.Client.Move(window.Id, 0, 100);

        await Until(async () => (await Shoot(harness)).Pixel(600, 114) == "3C3C3C");
    }

    [CompositorFact]
    public async Task ACroppedScreenshotReportsWhatWasCut()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient client = CompositorRawClient.Connect(harness);

        JsonObject reply = await client.Ok("screenshot", new JsonObject { ["path"] = "/run/autosys/edge.png", ["x"] = 1200, ["y"] = 700, ["width"] = 200, ["height"] = 100 });

        PngImage image = PngImage.Load(Path.Combine(harness.RunDirectory, "edge.png"));
        Assert.Equal((80, 20), (reply["width"]!.GetValue<int>(), reply["height"]!.GetValue<int>()));
        Assert.Equal((80, 20), (image.Width, image.Height));
    }

    [CompositorFact]
    public async Task ThePrimaryMonitorAndRefreshRateSurviveARestart()
    {
        string saved;
        await using (CompositorHarness harness = new())
        {
            await harness.Start("1280x720,1024x768", "primary = HEADLESS-1");
            await harness.Client.SetPrimary("HEADLESS-2");
            await harness.Client.SetOutput("HEADLESS-1", "800x600@30");
            saved = File.ReadAllText(Path.Combine(harness.RunDirectory, "data", "outputs.conf"));
        }

        await using CompositorHarness restarted = new();
        Directory.CreateDirectory(Path.Combine(restarted.RunDirectory, "data"));
        File.WriteAllText(Path.Combine(restarted.RunDirectory, "data", "outputs.conf"), saved);
        await restarted.Start("1280x720,1024x768", "primary = HEADLESS-1");
        await using CompositorRawClient client = CompositorRawClient.Connect(restarted);
        JsonArray outputs = (await client.Ok("list_outputs"))["outputs"]!.AsArray();
        JsonObject first = outputs.Select(o => o!.AsObject()).Single(o => o["name"]!.GetValue<string>() == "HEADLESS-1");
        JsonObject second = outputs.Select(o => o!.AsObject()).Single(o => o["name"]!.GetValue<string>() == "HEADLESS-2");

        Assert.True(second["primary"]!.GetValue<bool>());
        Assert.Equal((800, 30000), (first["width"]!.GetValue<int>(), first["refresh"]!.GetValue<int>()));
    }

    [CompositorFact]
    public async Task AWallpaperFromTheConfigurationStaysClearedAfterARestart()
    {
        string config = "output.HEADLESS-1.wallpaper = /run/autosys/w.png";
        string saved;
        await using (CompositorHarness harness = new())
        {
            Directory.CreateDirectory(Path.Combine(harness.RunDirectory, "data"));
            PngWriter.Solid(Path.Combine(harness.RunDirectory, "w.png"), 32, 18, 0x11, 0x22, 0x33);
            await harness.Start("1280x720", config);
            await harness.Client.SetWallpaper("HEADLESS-1", null);
            saved = File.ReadAllText(Path.Combine(harness.RunDirectory, "data", "wallpapers.conf"));
        }

        await using CompositorHarness restarted = new();
        Directory.CreateDirectory(Path.Combine(restarted.RunDirectory, "data"));
        PngWriter.Solid(Path.Combine(restarted.RunDirectory, "w.png"), 32, 18, 0x11, 0x22, 0x33);
        File.WriteAllText(Path.Combine(restarted.RunDirectory, "data", "wallpapers.conf"), saved);
        await restarted.Start("1280x720", config);

        Assert.Equal("1E1E1E", (await Shoot(restarted)).Pixel(10, 10));
    }

    [CompositorFact]
    public async Task ATextCanBeDraggedFromOneWindowToAnother()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating);
        (CompositorClientOutput target, WindowInfo to) = await Open(harness, "test.target", "--accept-drop");
        await harness.Client.Move(to.Id, 800, 100);
        (CompositorClientOutput source, WindowInfo from) = await Open(harness, "test.source", "--drag", "dragged words", "--color", "cc3333");
        await harness.Client.Move(from.Id, 50, 100);

        await harness.Client.InjectMotion(150, 200);
        await source.WaitFor("POINTER_ENTER");
        await harness.Client.InjectButton("left", "press");
        await source.WaitFor("DRAG_STARTED");
        await harness.Client.InjectMotion(600, 600);
        await Until(async () => (await Shoot(harness)).Pixel(625, 625) == "FFFF00");
        await harness.Client.InjectMotion(900, 200);
        await target.WaitFor("DND_ENTER");
        await harness.Client.InjectButton("left", "release");

        await target.WaitFor("DND_DROP dragged words");
        await Until(async () => (await Shoot(harness)).Pixel(925, 225) != "FFFF00");
    }

    [CompositorFact]
    public async Task ASelectionThatIsNeverFinishedDoesNotBlockTheNextRequest()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient events = CompositorRawClient.Connect(harness);
        await events.Ok("subscribe");
        (CompositorClientOutput output, _) = await Open(harness, "test.hang", "--copy", "half a text", "--copy-hang");
        await output.WaitFor("COPIED");

        for (int i = 0; i < 2; i++)
        {
            await events.Ok("request_selection");
            Assert.Equal("half a text", (await Event(events, "selection"))["text"]!.GetValue<string>());
        }
    }

    [CompositorFact]
    public async Task AnX11MenuTakesItsClicksOverTheBorderOfAWindow()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating, xwayland: true);
        CompositorHello hello = await harness.Client.Hello();
        (_, WindowInfo window) = await Open(harness, "test.under", "--decoration", "server");
        await harness.Client.Move(window.Id, 200, 200);
        window = await harness.Get(window.Id);
        int edge = window.X + window.Width;
        await Task.Delay(1500);
        System.Diagnostics.Process menu = harness.StartProgram(hello.XDisplay, "/work/.build/cbuild/autosys-test-x11", "menu", $"{edge - 20}", $"{window.Y}", "200", "100");
        CompositorClientOutput output = new(menu);
        await Until(async () => (await Shoot(harness)).Pixel(edge + 2, window.Y + 50) == "FF8800");

        await harness.Client.InjectMotion(edge + 2, window.Y + 50);
        await harness.Client.InjectButton("left", "press");
        await harness.Client.InjectMotion(edge + 60, window.Y + 50);
        await harness.Client.InjectButton("left", "release");

        await output.WaitFor("PRESSED");
        Assert.Equal(window.Width, (await harness.Get(window.Id)).Width);
    }

    [CompositorFact]
    public async Task AnX11WindowThatMapsFullscreenHasATitleBarAfterwards()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", floating, xwayland: true);
        CompositorHello hello = await harness.Client.Hello();
        await Task.Delay(1500);
        harness.StartProgram(hello.XDisplay, "/work/.build/cbuild/autosys-test-x11", "fullscreen", "0", "0", "400", "300");
        WindowInfo window = await harness.WaitForWindow(w => w.Kind == WindowKind.X11, 20);
        Assert.True(window.Fullscreen);

        await using CompositorRawClient client = CompositorRawClient.Connect(harness);
        await client.Ok("fullscreen", new JsonObject { ["window"] = window.Id, ["value"] = false });
        window = await harness.Get(window.Id);

        Assert.True(window.Decorated);
        await Until(async () => await TitleBar(harness, window) == "3C3C3C");
    }
}
