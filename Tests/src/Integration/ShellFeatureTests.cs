namespace Markwardt.AutoSystem.Tests;

/// <summary>The real shell under the headless compositor, with fake system tools first on the path: what the user does reaches the machine.</summary>
[Trait("Category", "Slow")]
public sealed class ShellFeatureTests
{
    private static string? FindCtrl()
    {
        string root = Path.Combine(ChrootRoot.Repository, "Ctrl", "bin");
        return !Directory.Exists(root) ? null : Directory.GetFiles(root, "ctrl", SearchOption.AllDirectories)
            .Where(path => File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "libhostpolicy.so")))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static string Prepare(CompositorHarness harness)
    {
        string ctrl = FindCtrl() ?? throw new InvalidOperationException("The ctrl binary is not built under Ctrl/bin.");
        string source = Path.Combine(ChrootRoot.Repository, "System");
        string target = Path.Combine(harness.RunDirectory, "system");
        foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories).Prepend(source))
        {
            string copy = Path.Combine(target, Path.GetRelativePath(source, directory));
            Directory.CreateDirectory(copy);
            foreach (string file in Directory.GetFiles(directory))
            {
                File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
            }
        }

        string data = Path.Combine(harness.RunDirectory, "data");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "setup-state.json"), "{\"complete\":true}");
        File.WriteAllText(Path.Combine(data, "tour-seen"), string.Empty);
        Directory.CreateDirectory(Path.Combine(harness.RunDirectory, "bin"));
        return $"env HOME=/run/autosys/home PATH=/run/autosys/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin SDL_VIDEODRIVER=wayland /work/{Path.GetRelativePath(ChrootRoot.Repository, ctrl)} /run/autosys/system/Shell.ctrl";
    }

    private static void Tool(CompositorHarness harness, string name, string body)
    {
        string path = Path.Combine(harness.RunDirectory, "bin", name);
        File.WriteAllText(path, "#!/bin/bash\n" + body + "\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static async Task Until(CompositorHarness harness, Func<bool> condition, string what, int seconds = 30)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Timed out waiting for {what}. Log:\n{harness.Log}");
            await Task.Delay(250);
        }
    }

    private static async Task Type(CompositorHarness harness, CompositorRawClient raw, string text)
    {
        await harness.Client.OpenQuery();
        await Task.Delay(1500);
        await raw.Ok("inject_text", new JsonObject { ["text"] = text });
        await Task.Delay(1200);
        await harness.Client.InjectKey("enter");
    }

    [CompositorFact]
    public async Task ThePrintKeySavesAScreenshotInPictures()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        string pictures = Path.Combine(harness.RunDirectory, "home", "Pictures");

        DateTime deadline = DateTime.UtcNow.AddSeconds(30);
        while (!(Directory.Exists(pictures) && Directory.GetFiles(pictures, "Screenshot *.png").Length > 0))
        {
            Assert.True(DateTime.UtcNow < deadline, $"No screenshot was saved. Log:\n{harness.Log}");
            await harness.Client.InjectKey("print");
            await Task.Delay(1500);
        }

        PngImage picture = PngImage.Load(Directory.GetFiles(pictures, "Screenshot *.png")[0]);
        Assert.Equal(1280, picture.Width);
        Assert.Equal(720, picture.Height);
    }

    [CompositorFact]
    public async Task TheVolumeKeysOfALaptopChangeTheSpeakerVolume()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "wpctl", "echo \"wpctl $*\" >> /run/autosys/calls\ncase \"$1\" in\n  get-volume) echo 'Volume: 0.40' ;;\nesac");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        DateTime deadline = DateTime.UtcNow.AddSeconds(30);
        while (!(File.Exists(calls) && File.ReadAllText(calls).Contains("set-volume -l 1.0 @DEFAULT_AUDIO_SINK@ 5%+", StringComparison.Ordinal)))
        {
            Assert.True(DateTime.UtcNow < deadline, $"The volume was not raised. Log:\n{harness.Log}");
            await harness.Client.InjectKey("115");
            await Task.Delay(1500);
        }

        await harness.Client.InjectKey("114");
        await Until(harness, () => File.ReadAllText(calls).Contains("set-volume @DEFAULT_AUDIO_SINK@ 5%-", StringComparison.Ordinal), "the volume to be lowered");
        await harness.Client.InjectKey("113");
        await Until(harness, () => File.ReadAllText(calls).Contains("set-mute @DEFAULT_AUDIO_SINK@ toggle", StringComparison.Ordinal), "the sound to be muted");
    }

    [CompositorFact]
    public async Task TheCloseButtonOfAnOverviewTileClosesThatWindow()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        System.Diagnostics.Process client = harness.StartClient("--app-id", "test.a", "--title", "Window A", "--color", "3366cc");
        WindowInfo opened = await harness.WaitForWindow(window => window.AppId == "test.a", 30);
        await harness.Client.SetMode(DesktopMode.Overview);

        DateTime deadline = DateTime.UtcNow.AddSeconds(40);
        while ((await harness.Client.ListWindows()).Any(window => window.Id == opened.Id))
        {
            Assert.True(DateTime.UtcNow < deadline, $"The window was not closed. Log:\n{harness.Log}");
            await harness.Client.InjectMotion(591, 314);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }

        client.Kill();
    }

    [CompositorFact]
    public async Task TheQuickSettingsOfTheOverviewTurnDoNotDisturbOn()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await harness.Client.SetMode(DesktopMode.Overview);

        DateTime deadline = DateTime.UtcNow.AddSeconds(40);
        while (!(await raw.Ok("get_quiet"))["enabled"]!.GetValue<bool>())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Quiet was not turned on. Log:\n{harness.Log}");
            await harness.Client.InjectMotion(60, 251);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }
    }

    [CompositorFact]
    public async Task TheProgramsButtonOfTheOverviewShowsTheProgramSearch()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await harness.Client.SetMode(DesktopMode.Overview);

        async Task<string> Field(string name)
        {
            await harness.Client.Screenshot($"/run/autosys/{name}.png", "HEADLESS-1");
            return PngImage.Load(Path.Combine(harness.RunDirectory, $"{name}.png")).Pixel(800, 129);
        }

        await Task.Delay(5000);
        string before = await Field("before");
        DateTime deadline = DateTime.UtcNow.AddSeconds(40);
        string after = before;
        while (after == before)
        {
            Assert.True(DateTime.UtcNow < deadline, $"The program search did not appear. Log:\n{harness.Log}");
            await harness.Client.InjectMotion(440, 41);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
            after = await Field("after");
        }
    }

    [CompositorFact]
    public async Task AFolderButtonOfTheProgramListOpensTheFolder()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "xdg-open", "echo \"xdg-open $*\" >> /run/autosys/calls");
        string documents = Path.Combine(harness.RunDirectory, "home", "Documents");
        Directory.CreateDirectory(documents);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await harness.Client.SetMode(DesktopMode.Overview);
        await Task.Delay(5000);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        DateTime deadline = DateTime.UtcNow.AddSeconds(60);
        bool shown = false;
        while (!(File.Exists(calls) && File.ReadAllText(calls).Contains("/home/Documents", StringComparison.Ordinal)))
        {
            Assert.True(DateTime.UtcNow < deadline, $"The folder was not opened. Log:\n{harness.Log}");
            if (!shown)
            {
                await harness.Client.InjectMotion(463, 41);
                await Task.Delay(500);
                await harness.Client.InjectButton();
                await Task.Delay(2500);
                shown = true;
            }

            await harness.Client.InjectMotion(393, 241);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }
    }

    [CompositorFact]
    public async Task ARecentFileOfTheProgramListIsOpened()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "xdg-open", "echo \"xdg-open $*\" >> /run/autosys/calls");
        string documents = Path.Combine(harness.RunDirectory, "home", "Documents");
        Directory.CreateDirectory(documents);
        File.WriteAllText(Path.Combine(documents, "Budget 2026.txt"), "x");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await harness.Client.SetMode(DesktopMode.Overview);
        await Task.Delay(5000);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        DateTime deadline = DateTime.UtcNow.AddSeconds(60);
        bool shown = false;
        while (!(File.Exists(calls) && File.ReadAllText(calls).Contains("Budget 2026.txt", StringComparison.Ordinal)))
        {
            Assert.True(DateTime.UtcNow < deadline, $"The file was not opened. Log:\n{harness.Log}");
            if (!shown)
            {
                await harness.Client.InjectMotion(440, 41);
                await Task.Delay(500);
                await harness.Client.InjectButton();
                await Task.Delay(2500);
                shown = true;
            }

            await harness.Client.InjectMotion(450, 304);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }
    }

    [CompositorFact]
    public async Task TheClipboardViewOfTheOverviewCopiesAnOlderItemAgain()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await raw.Ok("set_clipboard", new JsonObject { ["text"] = "first thing", ["secret"] = false });
        await raw.Ok("set_clipboard", new JsonObject { ["text"] = "second thing", ["secret"] = false });
        await harness.Client.SetMode(DesktopMode.Overview);
        await Task.Delay(5000);

        DateTime deadline = DateTime.UtcNow.AddSeconds(60);
        bool shown = false;
        while ((await raw.Ok("get_clipboard"))["items"]!.AsArray()[0]!.GetValue<string>() != "first thing")
        {
            Assert.True(DateTime.UtcNow < deadline, $"The older item was not copied again. Log:\n{harness.Log}");
            if (!shown)
            {
                await harness.Client.InjectMotion(560, 41);
                await Task.Delay(500);
                await harness.Client.InjectButton();
                await Task.Delay(2500);
                shown = true;
            }

            await harness.Client.InjectMotion(1200, 217);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }
    }

    [CompositorFact]
    public async Task ALockPasswordIsSetFromTheConfigurationPage()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await Task.Delay(8000);

        async Task Click(int x, int y)
        {
            await harness.Client.InjectMotion(x, y);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }

        await Click(226, 17);
        await Task.Delay(3000);
        await Click(820, 478);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "hunter2" });
        await Task.Delay(1000);
        await Click(790, 523);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "hunter2" });
        await Task.Delay(1000);
        await Click(1089, 523);

        string lockFile = Path.Combine(harness.RunDirectory, "data", "lock");
        await Until(harness, () => File.Exists(lockFile), "the lock password to be saved");
        Assert.StartsWith("pbkdf2-sha256$", File.ReadAllText(lockFile), StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", File.ReadAllText(lockFile), StringComparison.Ordinal);
    }

    [CompositorFact]
    public async Task TheNotificationsViewOfTheOverviewListsAndClearsTheMissedOnes()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await raw.Ok("notify", new JsonObject { ["title"] = "Mail", ["body"] = "Two new messages", ["timeout_ms"] = 200 });
        Assert.Single((await raw.Ok("get_notifications"))["items"]!.AsArray());
        await harness.Client.SetMode(DesktopMode.Overview);
        await Task.Delay(5000);

        DateTime deadline = DateTime.UtcNow.AddSeconds(60);
        bool shown = false;
        while ((await raw.Ok("get_notifications"))["items"]!.AsArray().Count > 0)
        {
            Assert.True(DateTime.UtcNow < deadline, $"The notifications were not cleared. Log:\n{harness.Log}");
            if (!shown)
            {
                await harness.Client.InjectMotion(690, 41);
                await Task.Delay(500);
                await harness.Client.InjectButton();
                await Task.Delay(2500);
                shown = true;
            }

            await harness.Client.InjectMotion(1222, 130);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }
    }

    [CompositorFact]
    public async Task TheComputerCardOfTheConfigurationPageRenamesTheComputer()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "hostname", "echo test-box");
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await Task.Delay(8000);

        async Task Click(int x, int y)
        {
            await harness.Client.InjectMotion(x, y);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }

        await Click(226, 17);
        await Task.Delay(3000);
        await Click(772, 690);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "my-pc" });
        await Task.Delay(1000);
        await Click(1072, 690);

        string calls = Path.Combine(harness.RunDirectory, "calls");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("hostnamectl set-hostname my-pc", StringComparison.Ordinal), "the computer to be renamed");
    }

    [CompositorFact]
    public async Task TheConfigurationPageScrollsToTheCardsBelowTheFold()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "hostname", "echo test-box");
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await Task.Delay(8000);

        async Task Click(int x, int y)
        {
            await harness.Client.InjectMotion(x, y);
            await Task.Delay(500);
            await harness.Client.InjectButton();
            await Task.Delay(1500);
        }

        await Click(226, 17);
        await Task.Delay(3000);
        await harness.Client.InjectMotion(1000, 300);
        await Task.Delay(1000);
        await harness.Client.InjectMotion(1010, 310);
        await Task.Delay(1000);
        for (int i = 0; i < 8; i++)
        {
            await raw.Ok("inject_axis", new JsonObject { ["dy"] = 3 });
            await Task.Delay(500);
        }

        await Task.Delay(1000);
        await Click(775, 482);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "fr" });
        await Task.Delay(1000);
        await Click(1074, 482);

        string calls = Path.Combine(harness.RunDirectory, "calls");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("locale-gen", StringComparison.Ordinal), "the language to be looked up after scrolling");
    }

    [CompositorFact]
    public async Task TheScreenshotButtonOfTheOverviewSavesAPictureOfTheDesktop()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await harness.Client.SetMode(DesktopMode.Overview);
        await Task.Delay(5000);
        string pictures = Path.Combine(harness.RunDirectory, "home", "Pictures");

        DateTime deadline = DateTime.UtcNow.AddSeconds(60);
        while (!(Directory.Exists(pictures) && Directory.GetFiles(pictures, "Screenshot *.png").Length > 0))
        {
            Assert.True(DateTime.UtcNow < deadline, $"No screenshot was saved. Log:\n{harness.Log}");
            if (await harness.Client.GetMode() == DesktopMode.Overview)
            {
                await harness.Client.InjectMotion(84, 330);
                await Task.Delay(500);
                await harness.Client.InjectButton();
            }

            await Task.Delay(2500);
        }

        Assert.NotEqual(DesktopMode.Overview, await harness.Client.GetMode());
    }

    [CompositorFact]
    public async Task SuperNShowsTheNotificationsThatWereMissed()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await raw.Ok("notify", new JsonObject { ["title"] = "Mail", ["body"] = "Two new messages", ["timeout_ms"] = 200 });
        await Task.Delay(3000);

        async Task<string> Toast(string name)
        {
            await harness.Client.Screenshot($"/run/autosys/{name}.png", "HEADLESS-1");
            return PngImage.Load(Path.Combine(harness.RunDirectory, $"{name}.png")).Pixel(780, 60);
        }

        string before = await Toast("before");
        DateTime deadline = DateTime.UtcNow.AddSeconds(40);
        string after = before;
        while (after == before)
        {
            Assert.True(DateTime.UtcNow < deadline, $"No notification list appeared. Log:\n{harness.Log}");
            await harness.Client.InjectKey("super", "press");
            await harness.Client.InjectKey("n");
            await harness.Client.InjectKey("super", "release");
            await Task.Delay(2000);
            after = await Toast("after");
        }
    }

    [CompositorFact]
    public async Task APluggedInDriveIsMountedWithoutAskingAnyone()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "lsblk", "if [ -f /run/autosys/mounted ]; then mount='\"/run/media/x/STICK\"'; else mount=null; fi\n" +
            "echo '{\"blockdevices\":[{\"path\":\"/dev/sdz1\",\"label\":\"STICK\",\"size\":\"8G\",\"fstype\":\"vfat\",\"mountpoint\":'\"$mount\"',\"type\":\"part\",\"rm\":true,\"hotplug\":true,\"pkname\":\"sdz\"}]}'");
        Tool(harness, "udisksctl", "echo \"$*\" >> /run/autosys/calls\ncase \"$1\" in\n  mount) touch /run/autosys/mounted; echo 'Mounted /dev/sdz1 at /run/media/x/STICK.' ;;\n  unmount) rm -f /run/autosys/mounted ;;\nesac");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("mount --no-user-interaction -b /dev/sdz1", StringComparison.Ordinal), "the drive to be mounted");
    }

    [CompositorFact]
    public async Task AnUpdateThatWasStartedElsewhereIsFollowedUntilItEnds()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "systemctl", "echo \"systemctl $*\" >> /run/autosys/calls\ncase \"$*\" in\n  *ActiveState*)\n    if [ -f /run/autosys/started ] && [ ! -f /run/autosys/ended ]; then\n      if [ -f /run/autosys/polled ]; then touch /run/autosys/ended; echo inactive; else touch /run/autosys/polled; echo active; fi\n    else echo inactive; fi ;;\nesac");
        File.WriteAllText(Path.Combine(harness.RunDirectory, "started"), string.Empty);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await Until(harness, () => File.Exists(Path.Combine(harness.RunDirectory, "ended")), "the shell to follow the update to its end", 40);
    }
}
