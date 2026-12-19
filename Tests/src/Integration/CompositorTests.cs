namespace Markwardt.AutoSystem.Tests;

public sealed class CompositorTests
{
    private static async Task<(CompositorHarness Harness, WindowInfo Control)> StartWithShellWindows(string outputs)
    {
        CompositorHarness harness = new();
        await harness.Start(outputs, "primary = HEADLESS-1");
        List<string> names = [.. outputs.Split(',').Select((_, i) => $"HEADLESS-{i + 1}")];
        harness.StartClient("--app-id", "auto-system.control", "--title", "Control", "--color", "225588");
        foreach (string name in names)
        {
            harness.StartClient("--app-id", $"auto-system.overview.{name}", "--title", $"ov {name}", "--color", name == "HEADLESS-1" ? "552288" : "885522");
        }

        WindowInfo control = await harness.WaitForWindow(w => w.Role == WindowRole.Control);
        foreach (string name in names)
        {
            await harness.WaitForWindow(w => w.Role == WindowRole.Overview && w.AppId.EndsWith(name, StringComparison.Ordinal));
        }

        return (harness, control);
    }

    private static async Task Chord(CompositorHarness harness, string modifier, string key)
    {
        await harness.Client.InjectKey(modifier, "press");
        await harness.Client.InjectKey(key);
        await harness.Client.InjectKey(modifier, "release");
    }

    private static async Task<(CompositorHarness Harness, CompositorClientOutput Output, WindowInfo Window)> StartWithFocusedClient()
    {
        CompositorHarness harness = new();
        await harness.Start("1280x720", "primary = HEADLESS-1");
        System.Diagnostics.Process client = harness.StartClient("--app-id", "test.input", "--title", "Input", "--color", "3366cc");
        CompositorClientOutput output = new(client);
        WindowInfo window = await harness.WaitForWindow(w => w.AppId == "test.input");
        await harness.Client.Focus(window.Id);
        await output.WaitFor("KEYBOARD_ENTER");
        return (harness, output, window);
    }

    private static async Task<JsonObject> Grab(CompositorRawClient client, int id, string key, params string[] modifiers)
        => await client.Grab(id, key, modifiers);

    [CompositorFact]
    public async Task HoldingSuperAsksForSpeechAndLeavesATapATap()
    {
        CompositorHarness harness = new();
        await using (harness)
        {
            await harness.Start("1280x720", "voice_hold_ms = 150");
            await using CompositorRawClient events = CompositorRawClient.Connect(harness);
            await events.Ok("subscribe");

            await harness.Client.InjectKey("super", "press");
            Assert.Equal("started", (await events.NextEvent("voice"))!["state"]!.GetValue<string>());
            Assert.True(await harness.Client.IsQueryOpen());
            await harness.Client.InjectKey("super", "release");
            Assert.Equal("stopped", (await events.NextEvent("voice"))!["state"]!.GetValue<string>());
            Assert.True(await harness.Client.IsQueryOpen());
            Assert.NotEqual(DesktopMode.Overview, await harness.Client.GetMode());

            await harness.Client.CloseQuery();
            await harness.Client.InjectKey("super");
            Assert.True(await harness.Client.IsQueryOpen());
            Assert.Null(await events.NextEvent("voice", 400));
        }
    }

    [CompositorFact]
    public async Task ADraggedRegionIsReportedAndCanBeSavedOnItsOwn()
    {
        CompositorHarness harness = new();
        await using (harness)
        {
            await harness.Start("1280x720");
            harness.StartClient("--app-id", "test.region", "--title", "Region", "--color", "3366cc");
            WindowInfo window = await harness.WaitForWindow(w => w.AppId == "test.region");
            await using CompositorRawClient events = CompositorRawClient.Connect(harness);
            await events.Ok("subscribe");

            await events.Ok("select_region");
            await harness.Client.InjectMotion(100, 100);
            await harness.Client.InjectButton("left", "press");
            await harness.Client.InjectMotion(300, 250);
            await harness.Client.InjectButton("left", "release");
            JsonObject region = (await events.NextEvent("region"))!;
            Assert.False(region["cancelled"]!.GetValue<bool>());
            Assert.Equal((100, 100, 200, 150), (region["x"]!.GetValue<int>(), region["y"]!.GetValue<int>(), region["width"]!.GetValue<int>(), region["height"]!.GetValue<int>()));

            await events.Ok("screenshot", new JsonObject { ["path"] = "/run/autosys/part.png", ["x"] = 100, ["y"] = 100, ["width"] = 200, ["height"] = 150 });
            PngImage part = PngImage.Load(Path.Combine(harness.RunDirectory, "part.png"));
            Assert.Equal((200, 150, "3366CC"), (part.Width, part.Height, part.Pixel(50, 50)));

            await events.Ok("screenshot", new JsonObject { ["path"] = "/run/autosys/window.png", ["window"] = window.Id });
            PngImage whole = PngImage.Load(Path.Combine(harness.RunDirectory, "window.png"));
            Assert.Equal((window.Width, window.Height, "3366CC"), (whole.Width, whole.Height, whole.Pixel(50, 50)));

            await events.Ok("select_region");
            await harness.Client.InjectKey("esc");
            Assert.True((await events.NextEvent("region"))!["cancelled"]!.GetValue<bool>());
        }
    }

    [CompositorFact]
    public async Task TheSelectedTextIsReportedWhenAskedFor()
    {
        CompositorHarness harness = new();
        await using (harness)
        {
            await harness.Start("1280x720");
            await using CompositorRawClient events = CompositorRawClient.Connect(harness);
            await events.Ok("subscribe");
            await events.Ok("request_selection");
            Assert.Equal(string.Empty, (await events.NextEvent("selection"))!["text"]!.GetValue<string>());

            System.Diagnostics.Process client = harness.StartClient("--app-id", "test.copy", "--title", "Copy", "--copy", "words to work on");
            CompositorClientOutput output = new(client);
            await output.WaitFor("COPIED");
            string text = string.Empty;
            for (int attempt = 0; attempt < 50 && text != "words to work on"; attempt++)
            {
                await events.Ok("request_selection");
                text = (await events.NextEvent("selection"))!["text"]!.GetValue<string>();
                if (text != "words to work on")
                {
                    await Task.Delay(100);
                }
            }

            Assert.Equal("words to work on", text);
        }
    }

    [CompositorFact]
    public async Task TheActivityWindowSitsInACornerAndDoesNotTakeTheKeyboard()
    {
        CompositorHarness harness = new();
        await using (harness)
        {
            await harness.Start("1280x720");
            System.Diagnostics.Process app = harness.StartClient("--app-id", "test.app", "--title", "App", "--color", "3366cc");
            CompositorClientOutput output = new(app);
            await harness.WaitForWindow(w => w.AppId == "test.app");
            await output.WaitFor("KEYBOARD_ENTER");
            harness.StartClient("--app-id", "auto-system.activity", "--title", "auto-system.activity", "--width", "300", "--height", "90", "--color", "aa2222");
            await harness.WaitForWindow(w => w.Role == WindowRole.Activity);
            await Task.Delay(500);
            await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
            await raw.Ok("screenshot", new JsonObject { ["path"] = "/run/autosys/corner.png" });
            PngImage screen = PngImage.Load(Path.Combine(harness.RunDirectory, "corner.png"));
            Assert.Equal("AA2222", screen.Pixel(1280 - 100, 720 - 50));
            Assert.Equal("3366CC", screen.Pixel(100, 300));
            await harness.Client.InjectKey("enter");
            await output.WaitFor("KEY 28 pressed");
        }
    }

    [CompositorFact]
    public async Task PublishesTheDesktopForProgramsItDidNotStartAndRemovesItOnQuit()
    {
        CompositorHarness harness = new();
        await using (harness)
        {
            await harness.Start("1280x720", xwayland: true);
            string path = Path.Combine(harness.RunDirectory, "desktop.env");
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            while (!File.Exists(path))
            {
                await Task.Delay(50, timeout.Token);
            }

            string[] lines = await File.ReadAllLinesAsync(path, timeout.Token);
            Assert.Contains($"WAYLAND_DISPLAY={harness.Display}", lines);
            Assert.Contains("AUTOSYS_IPC_SOCKET=/run/autosys/auto-system.sock", lines);
            Assert.Contains("AUTOSYS_THUMB_DIR=/run/autosys/thumbs", lines);
            Assert.Contains(lines, line => line.StartsWith("DISPLAY=:", StringComparison.Ordinal));

            await harness.Client.Quit(timeout.Token);
            while (File.Exists(path))
            {
                await Task.Delay(50, timeout.Token);
            }
        }
    }

    [CompositorFact]
    public async Task StartsInControlModeAndRecognisesTheShellWindows()
    {
        (CompositorHarness harness, WindowInfo control) = await StartWithShellWindows("1280x720,800x600");
        await using (harness)
        {
            Assert.Equal(DesktopMode.Control, await harness.Client.GetMode());
            OutputInfo primary = (await harness.Client.ListOutputs()).Single(o => o.Primary);
            Assert.Equal("HEADLESS-1", primary.Name);
            Assert.Equal(primary.X, control.X);
            Assert.Equal(primary.Width, control.Width);
            Assert.Equal(primary.Height, control.Height);
            Assert.True(control.Maximized);
            Assert.False(control.Decorated);
            Assert.Equal(2, (await harness.Client.ListWindows()).Count(w => w.Role == WindowRole.Overview));
        }
    }

    [CompositorFact]
    public async Task SuperOpensTheQueryBoxThenTheOverviewThenTheControlScreen()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            harness.StartClient("--app-id", "auto-system.query.HEADLESS-1", "--title", "Query", "--color", "444444");
            WindowInfo query = await harness.WaitForWindow(w => w.Role == WindowRole.Query);
            Assert.Equal((800, 76), (query.Width, query.Height));
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());

            await harness.Client.InjectKey("super");
            Assert.True(await harness.Client.IsQueryOpen());
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
            await harness.Client.InjectKey("esc");
            Assert.False(await harness.Client.IsQueryOpen());
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());

            await harness.Client.InjectKey("super");
            await harness.Client.InjectKey("super");
            Assert.False(await harness.Client.IsQueryOpen());
            Assert.Equal(DesktopMode.Overview, await harness.Client.GetMode());
            await harness.Client.InjectKey("esc");
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
            Assert.True((await harness.Get(a.Id)).Focused);

            await harness.Client.InjectKey("super");
            await harness.Client.InjectKey("super");
            await harness.Client.InjectKey("super");
            Assert.Equal(DesktopMode.Control, await harness.Client.GetMode());
            await harness.Client.InjectKey("super");
            Assert.True(await harness.Client.IsQueryOpen());
            Assert.Equal(DesktopMode.Control, await harness.Client.GetMode());
            await harness.Client.InjectKey("super");
            await harness.Client.InjectKey("esc");
            Assert.Equal(DesktopMode.Control, await harness.Client.GetMode());
        }
    }

    [CompositorFact]
    public async Task WhileLockedSuperDoesNothingAndTheOverviewCannotBeShown()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            await harness.WaitForWindow(w => w.AppId == "test.a");
            await harness.Client.SetShortcutsLocked(true);

            await harness.Client.SetMode(DesktopMode.App);
            await harness.Client.InjectKey("super");
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
            Assert.False(await harness.Client.IsQueryOpen());
            await Assert.ThrowsAsync<CompositorException>(() => harness.Client.SetMode(DesktopMode.Overview));
            await harness.Client.SetMode(DesktopMode.Control);
            await harness.Client.InjectKey("super");
            Assert.Equal(DesktopMode.Control, await harness.Client.GetMode());

            await harness.Client.SetShortcutsLocked(false);
            await harness.Client.InjectKey("super");
            Assert.True(await harness.Client.IsQueryOpen());
        }
    }

    [CompositorFact]
    public async Task AltTabShowsASwitcherAndFocusesTheChoiceWhenAltIsReleased()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            harness.StartClient("--app-id", "test.b", "--title", "B", "--color", "33cc33");
            WindowInfo b = await harness.WaitForWindow(w => w.AppId == "test.b");
            harness.StartClient("--app-id", "test.c", "--title", "C", "--color", "3333cc");
            WindowInfo c = await harness.WaitForWindow(w => w.AppId == "test.c");
            Assert.True((await harness.Get(c.Id)).Focused);

            await Chord(harness, "alt", "tab");
            Assert.True((await harness.Get(b.Id)).Focused);
            await Chord(harness, "alt", "tab");
            Assert.True((await harness.Get(c.Id)).Focused);

            await harness.Client.InjectKey("alt", "press");
            await harness.Client.InjectKey("tab");
            await harness.Client.InjectKey("tab");
            await harness.Client.Screenshot("/run/autosys/switcher.png", "HEADLESS-1");
            string centre = PngImage.Load(Path.Combine(harness.RunDirectory, "switcher.png")).Pixel(640, 360);
            Assert.Contains(centre, new[] { "2D2D2D", "094771", "252526" });
            Assert.True((await harness.Get(c.Id)).Focused);
            await harness.Client.InjectKey("alt", "release");
            Assert.True((await harness.Get(a.Id)).Focused);
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());

            await harness.Client.InjectKey("alt", "press");
            await harness.Client.InjectKey("tab");
            await harness.Client.InjectKey("esc");
            await harness.Client.InjectKey("alt", "release");
            Assert.True((await harness.Get(a.Id)).Focused);

            await harness.Client.SetMode(DesktopMode.Control);
            await Chord(harness, "alt", "tab");
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
        }
    }

    [CompositorFact]
    public async Task SuperTabSwitchesBetweenTheWindowsOfTheFocusedMonitorOnly()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720,1024x768");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            IReadOnlyList<OutputInfo> outputs = await harness.Client.ListOutputs();
            OutputInfo one = outputs.Single(o => o.Name == "HEADLESS-1");
            OutputInfo two = outputs.Single(o => o.Name == "HEADLESS-2");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            await harness.Client.Maximize(a.Id, false);
            await harness.Client.Move(a.Id, two.X + 150, two.Y + 150);
            harness.StartClient("--app-id", "test.b", "--title", "B", "--color", "33cc33");
            WindowInfo b = await harness.WaitForWindow(w => w.AppId == "test.b");
            await harness.Client.Maximize(b.Id, false);
            await harness.Client.Move(b.Id, one.X + 100, one.Y + 150);
            harness.StartClient("--app-id", "test.c", "--title", "C", "--color", "3333cc");
            WindowInfo c = await harness.WaitForWindow(w => w.AppId == "test.c");
            await harness.Client.Maximize(c.Id, false);
            await harness.Client.Move(c.Id, one.X + 250, one.Y + 200);
            await harness.Client.Focus(c.Id);
            await Task.Delay(400);
            Assert.Equal("HEADLESS-1", (await harness.Get(c.Id)).Output);
            Assert.Equal("HEADLESS-2", (await harness.Get(a.Id)).Output);

            await Chord(harness, "super", "tab");
            WindowInfo focused = (await harness.Client.ListWindows()).Single(w => w.Focused);
            Assert.Equal("HEADLESS-1", focused.Output);
            Assert.NotEqual(c.Id, focused.Id);
            Assert.NotEqual(a.Id, focused.Id);
            Assert.False(await harness.Client.IsQueryOpen());
        }
    }

    [CompositorFact]
    public async Task AltF4AsksBeforeKillingTheFocusedWindowAndNeverOnTheControlScreen()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            System.Diagnostics.Process client = harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");

            await harness.Client.SetMode(DesktopMode.Control);
            await Chord(harness, "alt", "f4");
            await harness.Client.InjectKey("enter");
            await Task.Delay(500);
            Assert.False(client.HasExited);

            await harness.Client.SetMode(DesktopMode.App);
            await Chord(harness, "alt", "f4");
            await harness.Client.Screenshot("/run/autosys/confirm.png", "HEADLESS-1");
            Assert.NotEqual("CC3333", PngImage.Load(Path.Combine(harness.RunDirectory, "confirm.png")).Pixel(640, 360));
            await harness.Client.InjectKey("esc");
            await Task.Delay(500);
            Assert.False(client.HasExited);
            Assert.Contains(await harness.Client.ListWindows(), w => w.Id == a.Id);

            await Chord(harness, "alt", "f4");
            await harness.Client.InjectKey("enter");
            Assert.True(client.WaitForExit(5000));
            for (int i = 0; i < 50 && (await harness.Client.ListWindows()).Any(w => w.Id == a.Id); i++)
            {
                await Task.Delay(100);
            }

            Assert.DoesNotContain(await harness.Client.ListWindows(), w => w.Id == a.Id);
            Assert.Contains(await harness.Client.ListWindows(), w => w.Role == WindowRole.Control);
        }
    }

    [CompositorFact]
    public async Task SuperDShowsOnlyTheWallpapersAndSuperDAgainBringsTheWindowsBack()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            string wallpaper = Path.Combine(harness.RunDirectory, "wallpaper.png");
            PngWriter.Solid(wallpaper, 64, 36, 0x33, 0x66, 0x99);
            await harness.Client.SetWallpaper("HEADLESS-1", "/run/autosys/wallpaper.png");
            Assert.Equal("/run/autosys/wallpaper.png", (await harness.Client.ListOutputs()).Single().Wallpaper);

            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            await harness.Client.Screenshot("/run/autosys/app.png", "HEADLESS-1");
            Assert.Equal("CC3333", PngImage.Load(Path.Combine(harness.RunDirectory, "app.png")).Pixel(640, 360));

            await Chord(harness, "super", "d");
            Assert.Equal(DesktopMode.Desktop, await harness.Client.GetMode());
            await harness.Client.Screenshot("/run/autosys/desktop.png", "HEADLESS-1");
            PngImage desktop = PngImage.Load(Path.Combine(harness.RunDirectory, "desktop.png"));
            Assert.Equal("336699", desktop.Pixel(640, 360));
            Assert.Equal("336699", desktop.Pixel(10, 10));

            await Chord(harness, "super", "d");
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
            Assert.True((await harness.Get(a.Id)).Focused);

            await harness.Client.SetWallpaper("HEADLESS-1", null);
            await harness.Client.SetMode(DesktopMode.Desktop);
            await harness.Client.Screenshot("/run/autosys/cleared.png", "HEADLESS-1");
            Assert.NotEqual("336699", PngImage.Load(Path.Combine(harness.RunDirectory, "cleared.png")).Pixel(640, 360));
            await Assert.ThrowsAsync<CompositorException>(() => harness.Client.SetWallpaper("HEADLESS-1", "/run/autosys/missing.png"));
            await Assert.ThrowsAsync<CompositorException>(() => harness.Client.SetWallpaper("NOPE", null));
        }
    }

    [CompositorFact]
    public async Task WhileLockedAltTabAltF4AndSuperDDoNothing()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            System.Diagnostics.Process client = harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            harness.StartClient("--app-id", "test.b", "--title", "B", "--color", "33cc33");
            WindowInfo b = await harness.WaitForWindow(w => w.AppId == "test.b");
            await harness.Client.SetShortcutsLocked(true);

            await Chord(harness, "alt", "tab");
            Assert.True((await harness.Get(b.Id)).Focused);
            await Chord(harness, "super", "d");
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
            await Chord(harness, "alt", "f4");
            await Task.Delay(500);
            Assert.False(client.HasExited);
            await Assert.ThrowsAsync<CompositorException>(() => harness.Client.SetMode(DesktopMode.Desktop));
            Assert.Contains(await harness.Client.ListWindows(), w => w.Id == a.Id);
        }
    }

    [CompositorFact]
    public async Task SuperArrowsSnapTheFocusedWindowAndEdgeDragsDo()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333", "--decoration", "server");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            await harness.Client.SetMode(DesktopMode.App);
            await harness.Client.Maximize(a.Id, false);
            await Task.Delay(300);

            await Chord(harness, "super", "left");
            await Task.Delay(400);
            WindowInfo left = await harness.Get(a.Id);
            Assert.Equal((0, 640), (left.X, left.Width));
            await Chord(harness, "super", "right");
            await Task.Delay(400);
            WindowInfo right = await harness.Get(a.Id);
            Assert.Equal((640, 640), (right.X, right.Width));
            await Chord(harness, "super", "up");
            await Task.Delay(400);
            Assert.True((await harness.Get(a.Id)).Maximized);
            await Chord(harness, "super", "down");
            await Task.Delay(400);
            WindowInfo restored = await harness.Get(a.Id);
            Assert.False(restored.Maximized);
            Assert.True(restored.Width > 640 || restored.Width < 640);

            await harness.Client.InjectMotion(restored.X + 100, restored.Y - 14);
            await harness.Client.InjectButton("left", "press");
            await harness.Client.InjectMotion(1, 300);
            await harness.Client.InjectButton("left", "release");
            await Task.Delay(400);
            WindowInfo dragged = await harness.Get(a.Id);
            Assert.Equal((0, 640), (dragged.X, dragged.Width));
        }
    }

    [CompositorFact]
    public async Task ToastsAppearOnThePrimaryMonitor()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            string wallpaper = Path.Combine(harness.RunDirectory, "toast-wall.png");
            PngWriter.Solid(wallpaper, 64, 36, 0x20, 0x20, 0x80);
            await harness.Client.SetWallpaper("HEADLESS-1", "/run/autosys/toast-wall.png");
            await harness.Client.SetMode(DesktopMode.Desktop);
            await harness.Client.Notify("Build finished", "All tests passed", 3000);
            await harness.Client.Screenshot("/run/autosys/toast.png", "HEADLESS-1");
            PngImage image = PngImage.Load(Path.Combine(harness.RunDirectory, "toast.png"));
            Assert.Equal("202080", image.Pixel(300, 300));
            Assert.NotEqual("202080", image.Pixel(640, 16 + 8));
            Assert.Equal("202080", image.Pixel(1280 - 16 - 180, 16 + 8));
        }
    }

    [CompositorFact]
    public async Task NotificationsSentByProgramsOverDBusBecomeToastsAtTheTopCentre()
    {
        string root = Path.Combine(ChrootRoot.Repository, ".build", "trixie", "usr", "bin");
        if (!File.Exists(Path.Combine(root, "dbus-run-session")) || !File.Exists(Path.Combine(root, "busctl")))
        {
            return;
        }

        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            PngWriter.Solid(Path.Combine(harness.RunDirectory, "dbus-wall.png"), 64, 36, 0x20, 0x20, 0x80);
            await harness.Client.SetWallpaper("HEADLESS-1", "/run/autosys/dbus-wall.png");
            await harness.Client.SetMode(DesktopMode.Desktop);

            string script = "export AUTOSYS_NOTIFY_SOCKET=/run/autosys/notify.sock; export XDG_RUNTIME_DIR=$(mktemp -d); chmod 700 $XDG_RUNTIME_DIR; dbus-run-session -- bash -c '/work/.build/cbuild/auto-system-notifyd & sleep 1; "
                + "busctl --user call org.freedesktop.Notifications /org/freedesktop/Notifications org.freedesktop.Notifications Notify susssasa{sv}i Mail 0 \"\" \"New mail\" \"From <b>Ann</b> &amp; Bob\" 0 0 8000; "
                + "busctl --user call org.freedesktop.Notifications /org/freedesktop/Notifications org.freedesktop.Notifications GetServerInformation; sleep 1'";
            System.Diagnostics.Process program = harness.StartProgram(null, "bash", "-c", script);
            Task<string> errors = program.StandardError.ReadToEndAsync();
            string output = await program.StandardOutput.ReadToEndAsync();
            await program.WaitForExitAsync();
            string errorText = await errors;
            Assert.True(output.Contains("u 1", StringComparison.Ordinal), $"{output} / {errorText}");
            Assert.Contains("Auto System", output, StringComparison.Ordinal);

            await harness.Client.Screenshot("/run/autosys/dbus-toast.png", "HEADLESS-1");
            PngImage image = PngImage.Load(Path.Combine(harness.RunDirectory, "dbus-toast.png"));
            Assert.True(image.Pixel(640, 16 + 8) != "202080", $"no toast; notifyd said: {errorText}");
            Assert.Equal("202080", image.Pixel(100, 300));
        }
    }

    [CompositorFact]
    public async Task WallpapersTakeTurnsAndTheOrderSurvivesRemoval()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            PngWriter.Solid(Path.Combine(harness.RunDirectory, "w1.png"), 32, 18, 0x11, 0x22, 0x33);
            PngWriter.Solid(Path.Combine(harness.RunDirectory, "w2.png"), 32, 18, 0x44, 0x55, 0x66);
            PngWriter.Solid(Path.Combine(harness.RunDirectory, "w3.png"), 32, 18, 0x77, 0x88, 0x99);
            await harness.Client.AddWallpaper("HEADLESS-1", "/run/autosys/w1.png");
            await harness.Client.AddWallpaper("HEADLESS-1", "/run/autosys/w2.png");
            await harness.Client.AddWallpaper("HEADLESS-1", "/run/autosys/w3.png");
            await harness.Client.AddWallpaper("HEADLESS-1", "/run/autosys/w3.png");
            OutputInfo info = (await harness.Client.ListOutputs()).Single();
            Assert.Equal(3, info.Wallpapers.Count);
            Assert.Equal("/run/autosys/w1.png", info.Wallpaper);
            await harness.Client.SetMode(DesktopMode.Desktop);

            async Task<string> Colour()
            {
                await harness.Client.Screenshot("/run/autosys/rot.png", "HEADLESS-1");
                return PngImage.Load(Path.Combine(harness.RunDirectory, "rot.png")).Pixel(640, 360);
            }

            Assert.Equal("112233", await Colour());
            await harness.Client.NextWallpaper();
            Assert.Equal("445566", await Colour());
            await harness.Client.RemoveWallpaper("HEADLESS-1", "/run/autosys/w2.png");
            Assert.Equal(2, (await harness.Client.ListOutputs()).Single().Wallpapers.Count);
            Assert.Equal("778899", await Colour());
            await harness.Client.NextWallpaper();
            Assert.Equal("112233", await Colour());
            await harness.Client.SetWallpaperInterval(900);
            Assert.Equal(900, (await harness.Client.ListOutputs()).Single().WallpaperInterval);
            await Assert.ThrowsAsync<CompositorException>(() => harness.Client.AddWallpaper("HEADLESS-1", "/run/autosys/missing.png"));
        }
    }

    [CompositorFact]
    public async Task ThePasswordLocksTheComputerAtStartAndSuperLLocksItAgain()
    {
        CompositorHarness harness = new();
        string data = Path.Combine(harness.RunDirectory, "data");
        Directory.CreateDirectory(data);
        await new LockPassword(Path.Combine(data, "lock")).Set("correct horse");
        await using (harness)
        {
            await harness.Start("1280x720", "primary = HEADLESS-1");
            harness.StartClient("--app-id", "auto-system.control", "--title", "Control", "--color", "225588");
            await harness.WaitForWindow(w => w.Role == WindowRole.Control);
            Assert.True(await harness.Client.IsLocked());
            await harness.Client.Screenshot("/run/autosys/locked.png", "HEADLESS-1");
            Assert.NotEqual("225588", PngImage.Load(Path.Combine(harness.RunDirectory, "locked.png")).Pixel(10, 10));

            await harness.Client.InjectKey("super");
            Assert.False(await harness.Client.IsQueryOpen());
            foreach (string key in new[] { "w", "r", "o", "n", "g", "enter" })
            {
                await harness.Client.InjectKey(key);
            }

            Assert.True(await harness.Client.IsLocked());
            foreach (string key in new[] { "c", "o", "r", "r", "e", "c", "t", "space", "h", "o", "r", "s", "e", "enter" })
            {
                await harness.Client.InjectKey(key);
            }

            Assert.False(await harness.Client.IsLocked());
            await harness.Client.Screenshot("/run/autosys/unlocked.png", "HEADLESS-1");
            Assert.Equal("225588", PngImage.Load(Path.Combine(harness.RunDirectory, "unlocked.png")).Pixel(10, 10));

            await Chord(harness, "super", "l");
            Assert.True(await harness.Client.IsLocked());
            foreach (string key in new[] { "x", "backspace", "esc" })
            {
                await harness.Client.InjectKey(key);
            }

            Assert.True(await harness.Client.IsLocked());
            new LockPassword(Path.Combine(data, "lock")).Clear();
            await harness.Client.InjectKey("a");
            Assert.False(await harness.Client.IsLocked());
        }
    }

    [CompositorFact]
    public async Task ResumingFromSleepLocksTheScreenOnlyWhenThereIsAPassword()
    {
        CompositorHarness harness = new();
        string data = Path.Combine(harness.RunDirectory, "data");
        Directory.CreateDirectory(data);
        await new LockPassword(Path.Combine(data, "lock")).Set("secret");
        await using (harness)
        {
            await harness.Start("1280x720", "primary = HEADLESS-1");
            await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
            await harness.Client.InjectKey("s");
            await harness.Client.InjectKey("e");
            await harness.Client.InjectKey("c");
            await harness.Client.InjectKey("r");
            await harness.Client.InjectKey("e");
            await harness.Client.InjectKey("t");
            await harness.Client.InjectKey("enter");
            Assert.False(await harness.Client.IsLocked());

            await raw.Ok("simulate_resume");
            Assert.True(await harness.Client.IsLocked());

            new LockPassword(Path.Combine(data, "lock")).Clear();
            await harness.Client.InjectKey("a");
            Assert.False(await harness.Client.IsLocked());
            await raw.Ok("simulate_resume");
            Assert.False(await harness.Client.IsLocked());
        }
    }

    [CompositorFact]
    public async Task WithoutAPasswordAnyKeyUnlocksAndLockingIsRefusedWhileTheFirstRunIsShowing()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            await Chord(harness, "super", "l");
            Assert.True(await harness.Client.IsLocked());
            await harness.Client.InjectKey("x");
            Assert.False(await harness.Client.IsLocked());

            await harness.Client.SetShortcutsLocked(true);
            await Chord(harness, "super", "l");
            Assert.False(await harness.Client.IsLocked());
            await Assert.ThrowsAsync<CompositorException>(() => harness.Client.Lock());
        }
    }

    [CompositorFact]
    public async Task SuperWithAnotherKeyDoesNothingAndFocusingAWindowLeavesTheOverview()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A");
            harness.StartClient("--app-id", "test.b", "--title", "B");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            await harness.WaitForWindow(w => w.AppId == "test.b");
            await harness.Client.InjectKey("super", "press");
            await harness.Client.InjectKey("a");
            await harness.Client.InjectKey("super", "release");
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());

            await harness.Client.InjectKey("super");
            await harness.Client.Focus(a.Id);
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());
            Assert.True((await harness.Get(a.Id)).Focused);
        }
    }

    [CompositorFact]
    public async Task WindowsMaximizeMoveAndResize()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A", "--decoration", "server");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            Assert.True(a.Maximized);
            Assert.True(a.Decorated);

            await harness.Client.Maximize(a.Id, false);
            await Task.Delay(300);
            Assert.False((await harness.Get(a.Id)).Maximized);
            await harness.Client.Move(a.Id, 100, 100);
            await harness.Client.Resize(a.Id, 500, 300);
            await Task.Delay(300);
            WindowInfo moved = await harness.Get(a.Id);
            Assert.Equal((100, 128, 500, 300), (moved.X, moved.Y, moved.Width, moved.Height));

            await harness.Client.InjectMotion(300, 114);
            await harness.Client.InjectButton("left", "press");
            await harness.Client.InjectMotion(400, 214);
            await harness.Client.InjectButton("left", "release");
            WindowInfo dragged = await harness.Get(a.Id);
            Assert.Equal((200, 228), (dragged.X, dragged.Y));

            int bx = dragged.X + dragged.Width + 2;
            int by = dragged.Y + dragged.Height + 2;
            await harness.Client.InjectMotion(bx, by);
            await harness.Client.InjectButton("left", "press");
            await harness.Client.InjectMotion(bx + 60, by + 40);
            await harness.Client.InjectButton("left", "release");
            WindowInfo resized = await harness.Get(a.Id);
            Assert.Equal((560, 340), (resized.Width, resized.Height));

            await harness.Client.InjectMotion(resized.X + resized.Width - 42, resized.Y - 14);
            await harness.Client.InjectButton();
            Assert.True((await harness.Get(a.Id)).Maximized);
        }
    }

    [CompositorFact]
    public async Task AMonitorCanBeRotatedAndTheRotationIsRemembered()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            await harness.Client.SetOutput("HEADLESS-1", rotation: 90);
            await Task.Delay(500);
            OutputInfo turned = (await harness.Client.ListOutputs()).Single();
            Assert.Equal(90, turned.Rotation);
            Assert.Equal((720, 1280), (turned.Width, turned.Height));

            string saved = File.ReadAllText(Path.Combine(harness.RunDirectory, "data", "outputs.conf"));
            Assert.Contains("output.HEADLESS-1.rotation = 90", saved, StringComparison.Ordinal);

            CompositorException failure = await Assert.ThrowsAsync<CompositorException>(() => harness.Client.SetOutput("HEADLESS-1", rotation: 45));
            Assert.Contains("rotation must be", failure.Message, StringComparison.Ordinal);

            await harness.Client.SetOutput("HEADLESS-1", rotation: 0);
            await Task.Delay(500);
            OutputInfo upright = (await harness.Client.ListOutputs()).Single();
            Assert.Equal((0, 1280, 720), (upright.Rotation, upright.Width, upright.Height));
        }
    }

    [CompositorFact]
    public async Task AMonitorsResolutionAndPositionChangeAtOnceAndAreRemembered()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720,800x600");
        await using (harness)
        {
            await harness.Client.SetOutput("HEADLESS-1", mode: "1024x600");
            await harness.Client.SetOutput("HEADLESS-2", position: (1024, 100));
            await Task.Delay(500);
            IReadOnlyList<OutputInfo> outputs = await harness.Client.ListOutputs();
            OutputInfo first = outputs.Single(o => o.Name == "HEADLESS-1");
            OutputInfo second = outputs.Single(o => o.Name == "HEADLESS-2");
            Assert.Equal((1024, 600), (first.Width, first.Height));
            Assert.Equal((1024, 100), (second.X, second.Y));

            string saved = File.ReadAllText(Path.Combine(harness.RunDirectory, "data", "outputs.conf"));
            Assert.Contains("output.HEADLESS-1.mode = 1024x600", saved, StringComparison.Ordinal);
            Assert.Contains("output.HEADLESS-2.pos = 1024,100", saved, StringComparison.Ordinal);

            CompositorException failure = await Assert.ThrowsAsync<CompositorException>(() => harness.Client.SetOutput("NOPE", mode: "800x600"));
            Assert.Contains("no such output", failure.Message, StringComparison.Ordinal);
        }
    }

    [CompositorFact]
    public async Task TheSplashShowsUntilTheFirstWindowAndTheReadyMarkerAppears()
    {
        CompositorHarness harness = new();
        await using (harness)
        {
            await harness.Start("1280x720", "splash = true\nbackground = #225588\ndefault_maximize = false");
            await harness.Client.Screenshot("/run/autosys/splash.png", "HEADLESS-1");
            Assert.Equal("1E1E1E", PngImage.Load(Path.Combine(harness.RunDirectory, "splash.png")).Pixel(5, 5));
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (!File.Exists(Path.Combine(harness.RunDirectory, "compositor-ready")) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(100);
            }

            Assert.True(File.Exists(Path.Combine(harness.RunDirectory, "compositor-ready")));

            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            await harness.WaitForWindow(w => w.AppId == "test.a");
            await Task.Delay(500);
            await harness.Client.Screenshot("/run/autosys/nosplash.png", "HEADLESS-1");
            Assert.Equal("225588", PngImage.Load(Path.Combine(harness.RunDirectory, "nosplash.png")).Pixel(5, 5));
        }
    }

    [CompositorFact]
    public async Task TheSignInWindowHasOnlyACloseButtonAndNeverMaximizes()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "Other", "--decoration", "server");
            WindowInfo other = await harness.WaitForWindow(w => w.AppId == "test.a");
            await harness.Client.Maximize(other.Id, false);
            await Task.Delay(300);
            harness.StartClient("--app-id", "auto-system-signin", "--title", "Sign in", "--decoration", "server");
            WindowInfo signIn = await harness.WaitForWindow(w => w.AppId == "auto-system-signin");
            Assert.False(signIn.Maximized);
            Assert.True(signIn.Decorated);

            await harness.Client.Maximize(signIn.Id, true);
            await Task.Delay(300);
            WindowInfo after = await harness.Get(signIn.Id);
            Assert.False(after.Maximized);

            await harness.Client.Screenshot("/run/autosys/signin.png", "HEADLESS-1");
            PngImage image = PngImage.Load(Path.Combine(harness.RunDirectory, "signin.png"));
            int bar = after.Y - 28;
            int Bright(int from, int to)
            {
                int count = 0;
                for (int x = from; x < to; x++)
                {
                    for (int y = bar + 4; y < bar + 24; y++)
                    {
                        if (Convert.ToInt32(image.Pixel(x, y)[..2], 16) > 0x90)
                        {
                            count++;
                        }
                    }
                }

                return count;
            }

            int right = after.X + after.Width;
            Assert.True(Bright(right - 28, right) > 10, "the close button should be drawn");
            Assert.Equal(0, Bright(right - 56, right - 28));
        }
    }

    [CompositorFact]
    public async Task ThumbnailsAndScreenshotsShowTheRightPixels()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720,800x600");
        await using (harness)
        {
            harness.StartClient("--app-id", "test.a", "--title", "A", "--color", "cc3333");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");

            string path = (await harness.Client.Thumbnail(a.Id)).Replace("/run/autosys", harness.RunDirectory, StringComparison.Ordinal);
            Thumbnail? thumbnail = await new ThumbnailReader().Read(path);
            Assert.NotNull(thumbnail);
            ReadOnlySpan<byte> pixels = thumbnail.Pixels.Span;
            int middle = ((thumbnail.Height / 2) * thumbnail.Stride) + ((thumbnail.Width / 2) * 4);
            Assert.Equal([0x33, 0x33, 0xCC], pixels.Slice(middle, 3).ToArray());

            string shot = Path.Combine(harness.RunDirectory, "control.png");
            await harness.Client.SetMode(DesktopMode.Control);
            await harness.Client.Screenshot("/run/autosys/control.png", "HEADLESS-1");
            Assert.Equal("225588", PngImage.Load(shot).Pixel(640, 360));

            await harness.Client.SetMode(DesktopMode.Overview);
            await harness.Client.Screenshot("/run/autosys/overview.png", "HEADLESS-2");
            Assert.Equal("885522", PngImage.Load(Path.Combine(harness.RunDirectory, "overview.png")).Pixel(400, 300));
        }
    }

    [CompositorFact]
    public async Task ClosingAWindowEndsTheClientAndAnnouncesIt()
    {
        (CompositorHarness harness, _) = await StartWithShellWindows("1280x720");
        await using (harness)
        {
            TaskCompletionSource<int> closed = new();
            harness.Client.EventReceived += e =>
            {
                if (e is WindowClosedEvent c)
                {
                    closed.TrySetResult(c.Id);
                }
            };
            await harness.Client.Subscribe();
            System.Diagnostics.Process client = harness.StartClient("--app-id", "test.a", "--title", "A");
            WindowInfo a = await harness.WaitForWindow(w => w.AppId == "test.a");
            await harness.Client.Close(a.Id);
            Assert.Equal(a.Id, await closed.Task.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.True(client.WaitForExit(5000));
        }
    }

    [CompositorFact]
    public async Task X11ApplicationsGetDecoratedWindowsToo()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1024x768", xwayland: true);
        CompositorHello hello = await harness.Client.Hello();
        Assert.NotNull(hello.XDisplay);
        await Task.Delay(1500);
        harness.StartProgram(hello.XDisplay, "xeyes", "-geometry", "300x200+10+10");
        WindowInfo window = await harness.WaitForWindow(w => w.Kind == WindowKind.X11, 20);
        Assert.True(window.Maximized);
        Assert.True(window.Decorated);
        await harness.Client.Maximize(window.Id, false);
        await harness.Client.Resize(window.Id, 400, 300);
        await Task.Delay(300);
        WindowInfo resized = await harness.Get(window.Id);
        Assert.Equal((400, 300), (resized.Width, resized.Height));
        Assert.False(string.IsNullOrEmpty(await harness.Client.Thumbnail(window.Id)));
    }

    [CompositorFact]
    public async Task X11ApplicationsOfAnotherUserConnectOnlyWhenTheirUserIsAllowed()
    {
        string[] spec = ChrootRoot.UserSpec.Split(':');
        string other = $"{int.Parse(spec[0], System.Globalization.CultureInfo.InvariantCulture) + 1}:{int.Parse(spec[1], System.Globalization.CultureInfo.InvariantCulture) + 1}";
        string otherName = $"autosys-test-{other.Split(':')[0]}";
        await using CompositorHarness harness = new();
        harness.PrepareUser(other);
        await harness.Start("1024x768", $"x11_allow_user = {otherName}", xwayland: true);
        CompositorHello hello = await harness.Client.Hello();
        string lastOutput = string.Empty;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            await Task.Delay(1500);
            System.Diagnostics.Process client = harness.StartProgramAs(other, hello.XDisplay, "xeyes");
            try
            {
                WindowInfo window = await harness.WaitForWindow(w => w.Kind == WindowKind.X11, 5);
                Assert.Equal(WindowKind.X11, window.Kind);
                return;
            }
            catch (TimeoutException)
            {
                Task<string> output = client.StandardError.ReadToEndAsync();
                await Task.WhenAny(output, Task.Delay(500));
                lastOutput = output.IsCompleted ? output.Result : "(still running)";
            }
        }

        throw new Xunit.Sdk.XunitException($"The window did not appear. Client output: {lastOutput}");
    }

    [CompositorFact]
    public async Task InputInjectionIsAlwaysOnAndReportedByHello()
    {
        (CompositorHarness harness, _, _) = await StartWithFocusedClient();
        await using (harness)
        {
            Assert.True((await harness.Client.Hello()).InputInjection);
            await Chord(harness, "super", "d");
            Assert.Equal(DesktopMode.Desktop, await harness.Client.GetMode());
        }
    }

    [CompositorFact]
    public async Task InjectAxisScrollsTheWindowUnderThePointerInNotches()
    {
        (CompositorHarness harness, CompositorClientOutput output, WindowInfo window) = await StartWithFocusedClient();
        await using (harness)
        {
            await harness.Client.InjectMotion(window.X + (window.Width / 2.0), window.Y + (window.Height / 2.0));
            await output.WaitFor("POINTER_ENTER");
            await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
            await raw.Ok("inject_axis", new JsonObject { ["dx"] = -1, ["dy"] = 2 });
            await raw.Ok("inject_axis", new JsonObject { ["dy"] = 0.5 });
            Assert.Equal("bad arguments", await raw.Fails("inject_axis"));

            IReadOnlyList<string> input = await output.Input(6);
            Assert.Contains("AXIS horizontal -15.00", input);
            Assert.Contains("AXIS120 horizontal -120", input);
            Assert.Contains("AXIS vertical 30.00", input);
            Assert.Contains("AXIS120 vertical 240", input);
            Assert.Contains("AXIS vertical 7.50", input);
            Assert.Contains("AXIS120 vertical 60", input);
        }
    }

    [CompositorFact]
    public async Task InjectTextTypesCharactersWithShiftReturnAndTabAndRefusesUntypableText()
    {
        (CompositorHarness harness, CompositorClientOutput output, _) = await StartWithFocusedClient();
        await using (harness)
        {
            await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
            string error = await raw.Fails("inject_text", new JsonObject { ["text"] = "ab\u65e5c" });
            Assert.Contains("\u65e5", error);
            Assert.Equal("bad arguments", await raw.Fails("inject_text"));
            await Task.Delay(300);
            Assert.Empty(await output.Input(1, 200));

            await raw.Ok("inject_text", new JsonObject { ["text"] = "Hi 5" });
            string[] expected =
            [
                "KEY 42 pressed", "KEY 35 pressed", "KEY 35 released", "KEY 42 released",
                "KEY 23 pressed", "KEY 23 released", "KEY 57 pressed", "KEY 57 released", "KEY 6 pressed", "KEY 6 released",
            ];
            Assert.Equal(expected, await output.Input(expected.Length));

            await raw.Ok("inject_text", new JsonObject { ["text"] = "a\n\t_" });
            string[] more =
            [
                "KEY 30 pressed", "KEY 30 released", "KEY 28 pressed", "KEY 28 released", "KEY 15 pressed", "KEY 15 released",
                "KEY 42 pressed", "KEY 12 pressed", "KEY 12 released", "KEY 42 released",
            ];
            Assert.Equal([.. expected, .. more], await output.Input(expected.Length + more.Length));
            await raw.Ok("inject_text", new JsonObject { ["text"] = string.Empty });
        }
    }

    [CompositorFact]
    public async Task GrabbedHotkeysAreSwallowedAndReportedOnlyToTheirOwner()
    {
        (CompositorHarness harness, CompositorClientOutput output, _) = await StartWithFocusedClient();
        await using (harness)
        {
            await using CompositorRawClient owner = CompositorRawClient.Connect(harness);
            await using CompositorRawClient other = CompositorRawClient.Connect(harness);
            await other.Ok("subscribe");
            Assert.True((await Grab(owner, 7, "F5"))["ok"]!.GetValue<bool>());
            Assert.True((await Grab(owner, 8, "A", "Control", "Shift"))["ok"]!.GetValue<bool>());

            await harness.Client.InjectKey("f5");
            JsonObject? fired = await owner.NextEvent("hotkey");
            Assert.Equal(7, fired!["hotkey"]!.GetValue<int>());
            await harness.Client.InjectKey("a");
            await output.WaitFor("KEY 30 released");
            Assert.DoesNotContain("KEY 63 pressed", output.Lines);
            Assert.DoesNotContain("KEY 63 released", output.Lines);

            await harness.Client.InjectKey("ctrl", "press");
            await harness.Client.InjectKey("a");
            Assert.Null(await owner.NextEvent("hotkey", 300));
            await harness.Client.InjectKey("shift", "press");
            await harness.Client.InjectKey("a");
            await harness.Client.InjectKey("shift", "release");
            await harness.Client.InjectKey("ctrl", "release");
            Assert.Equal(8, (await owner.NextEvent("hotkey"))!["hotkey"]!.GetValue<int>());
            Assert.Equal(2, output.Lines.Count(l => l == "KEY 30 pressed"));

            Assert.Null(await other.NextEvent("hotkey", 300));
        }
    }

    [CompositorFact]
    public async Task HotkeyGrabsRejectReservedDuplicateAndExcessGrabsAndUngrabAndDisconnectRelease()
    {
        (CompositorHarness harness, CompositorClientOutput output, _) = await StartWithFocusedClient();
        await using (harness)
        {
            await using CompositorRawClient owner = CompositorRawClient.Connect(harness);
            await using CompositorRawClient other = CompositorRawClient.Connect(harness);
            Assert.Equal("reserved", (await Grab(owner, 1, "Escape"))["error"]!.GetValue<string>());
            Assert.Equal("reserved", (await Grab(owner, 1, "Tab", "Alt"))["error"]!.GetValue<string>());
            Assert.Equal("reserved", (await Grab(owner, 1, "F4", "Alt"))["error"]!.GetValue<string>());
            Assert.Equal("reserved", (await Grab(owner, 1, "D", "Super"))["error"]!.GetValue<string>());
            Assert.Equal("reserved", (await Grab(owner, 1, "Super"))["error"]!.GetValue<string>());
            Assert.Equal("unknown key", (await Grab(owner, 1, "nonsense"))["error"]!.GetValue<string>());
            Assert.Equal("unknown modifier", (await Grab(owner, 1, "F5", "Hyper"))["error"]!.GetValue<string>());
            Assert.Equal("bad arguments", await owner.Fails("grab_hotkey", new JsonObject { ["hotkey"] = 1, ["key"] = "F5" }));

            Assert.True((await Grab(owner, 1, "F5", "Super"))["ok"]!.GetValue<bool>());
            Assert.Equal("already grabbed", (await Grab(other, 1, "F5", "Super"))["error"]!.GetValue<string>());
            Assert.Equal("already grabbed", (await Grab(owner, 2, "F5", "Super"))["error"]!.GetValue<string>());
            Assert.Equal("hotkey id in use", (await Grab(owner, 1, "F6"))["error"]!.GetValue<string>());
            Assert.True((await Grab(other, 1, "F5"))["ok"]!.GetValue<bool>());

            await harness.Client.InjectKey("super", "press");
            await harness.Client.InjectKey("f5");
            await harness.Client.InjectKey("super", "release");
            Assert.Equal(1, (await owner.NextEvent("hotkey"))!["hotkey"]!.GetValue<int>());
            Assert.Null(await other.NextEvent("hotkey", 200));
            Assert.Equal(DesktopMode.App, await harness.Client.GetMode());

            Assert.Equal("no such hotkey", await other.Fails("ungrab_hotkey", new JsonObject { ["hotkey"] = 99 }));
            await owner.Ok("ungrab_hotkey", new JsonObject { ["hotkey"] = 1 });
            Assert.True((await Grab(other, 2, "F5", "Super"))["ok"]!.GetValue<bool>());
            await other.Ok("ungrab_hotkey", new JsonObject { ["hotkey"] = 2 });

            await harness.Client.InjectKey("f5");
            Assert.Equal(1, (await other.NextEvent("hotkey"))!["hotkey"]!.GetValue<int>());
            await other.Ok("ungrab_hotkey", new JsonObject { ["hotkey"] = 1 });
            await harness.Client.InjectKey("f5");
            await output.WaitFor("KEY 63 released");
            Assert.Contains("KEY 63 pressed", output.Lines);

            CompositorRawClient leaving = CompositorRawClient.Connect(harness);
            Assert.True((await Grab(leaving, 5, "F7"))["ok"]!.GetValue<bool>());
            Assert.Equal("already grabbed", (await Grab(other, 5, "F7"))["error"]!.GetValue<string>());
            await leaving.DisposeAsync();
            JsonObject regrab = await Grab(other, 5, "F7");
            for (int i = 0; i < 50 && !regrab["ok"]!.GetValue<bool>(); i++)
            {
                await Task.Delay(100);
                regrab = await Grab(other, 5, "F7");
            }

            Assert.True(regrab["ok"]!.GetValue<bool>());
        }
    }

    [CompositorFact]
    public async Task AClientMayHoldAtMostThirtyTwoHotkeys()
    {
        (CompositorHarness harness, _, _) = await StartWithFocusedClient();
        await using (harness)
        {
            await using CompositorRawClient owner = CompositorRawClient.Connect(harness);
            string[] keys = [.. Enumerable.Range('a', 26).Select(c => ((char)c).ToString()), "0", "1", "2", "3", "4", "5"];
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.True((await Grab(owner, i, keys[i]))["ok"]!.GetValue<bool>(), keys[i]);
            }

            Assert.Equal("too many hotkeys", (await Grab(owner, 100, "6"))["error"]!.GetValue<string>());
            await owner.Ok("ungrab_hotkey", new JsonObject { ["hotkey"] = 3 });
            Assert.True((await Grab(owner, 100, "6"))["ok"]!.GetValue<bool>());
        }
    }

    [CompositorFact]
    public async Task GrabbedHotkeysDoNotFireWhileTheLockScreenIsShowing()
    {
        CompositorHarness harness = new();
        string data = Path.Combine(harness.RunDirectory, "data");
        Directory.CreateDirectory(data);
        await new LockPassword(Path.Combine(data, "lock")).Set("secret");
        await using (harness)
        {
            await harness.Start("1280x720", "primary = HEADLESS-1");
            Assert.True(await harness.Client.IsLocked());
            await using CompositorRawClient owner = CompositorRawClient.Connect(harness);
            Assert.True((await Grab(owner, 1, "F5"))["ok"]!.GetValue<bool>());
            await harness.Client.InjectKey("f5");
            Assert.Null(await owner.NextEvent("hotkey", 400));

            await owner.Ok("inject_text", new JsonObject { ["text"] = "secret\n" });
            for (int i = 0; i < 50 && await harness.Client.IsLocked(); i++)
            {
                await Task.Delay(100);
            }

            Assert.False(await harness.Client.IsLocked());
            await harness.Client.InjectKey("f5");
            Assert.Equal(1, (await owner.NextEvent("hotkey"))!["hotkey"]!.GetValue<int>());
        }
    }
}
