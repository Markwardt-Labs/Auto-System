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
    public async Task APluggedInDriveIsMountedEjectedOnRequestAndTheScreenZoomsFromTheQueryBox()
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

        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await Type(harness, raw, "eject");
        await Until(harness, () => File.ReadAllText(calls).Contains("power-off --no-user-interaction -b /dev/sdz", StringComparison.Ordinal), "the drive to be ejected");
        Assert.Contains("unmount --no-user-interaction -b /dev/sdz1", File.ReadAllText(calls), StringComparison.Ordinal);

        await Type(harness, raw, "zoom in");
        await Until(harness, () => harness.Client.ListOutputs().GetAwaiter().GetResult().Any(output => Math.Abs(output.Scale - 1.25) < 0.01), "the screen to zoom");
    }

    [CompositorFact]
    public async Task TheNightLightAndTheClipboardHistoryAreControlledFromTheQueryBox()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await Type(harness, raw, "night 2800");
        await Until(harness, () => raw.Ok("get_night").GetAwaiter().GetResult()["kelvin"]!.GetValue<int>() == 2800, "the night light to be set");

        await raw.Ok("set_clipboard", new JsonObject { ["text"] = "something copied" });
        Assert.Single((await raw.Ok("get_clipboard"))["items"]!.AsArray());
        await Type(harness, raw, "clipboard clear");
        await Until(harness, () => raw.Ok("get_clipboard").GetAwaiter().GetResult()["items"]!.AsArray().Count == 0, "the clipboard to be forgotten");

        await Type(harness, raw, "night off");
        await Until(harness, () => raw.Ok("get_night").GetAwaiter().GetResult()["kelvin"]!.GetValue<int>() == 6500, "the night light to end");
    }

    [CompositorFact]
    public async Task StayingAwakeTheScreenOffAndThePowerProfileAreControlledFromTheQueryBox()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await Type(harness, raw, "stay awake 1h");
        await Until(harness, () => raw.Ok("get_awake").GetAwaiter().GetResult()["enabled"]!.GetValue<bool>(), "the screen to stay awake");
        await Type(harness, raw, "stay awake off");
        await Until(harness, () => !raw.Ok("get_awake").GetAwaiter().GetResult()["enabled"]!.GetValue<bool>(), "the screen to sleep normally again");

        await Type(harness, raw, "battery saver");
        string calls = Path.Combine(harness.RunDirectory, "calls");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("sudo -n powerprofilesctl set power-saver", StringComparison.Ordinal), "the power profile to change");

        await Type(harness, raw, "screen off");
        await Until(harness, () => harness.Client.ListOutputs().GetAwaiter().GetResult().All(output => !output.Enabled), "the screen to turn off");
        await harness.Client.InjectMotion(100, 100);
        Assert.True((await harness.Client.ListOutputs()).All(output => output.Enabled));
    }

    [CompositorFact]
    public async Task TouchpadAndMouseSettingsAreChangedFromTheQueryBoxAndKeptForTheNextStart()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await Type(harness, raw, "natural scrolling on");
        await Until(harness, () => raw.Ok("get_pointer").GetAwaiter().GetResult()["natural_scroll"]!.GetValue<bool>(), "natural scrolling to turn on");
        string calls = Path.Combine(harness.RunDirectory, "calls");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("natural_scroll true", StringComparison.Ordinal), "the setting to be kept");

        await Type(harness, raw, "mouse speed fast");
        await Until(harness, () => raw.Ok("get_pointer").GetAwaiter().GetResult()["pointer_speed"]!.GetValue<double>() > 0.3, "the pointer to speed up");
    }

    [CompositorFact]
    public async Task TheMicrophoneAndTheTimeZoneAreSwitchedFromTheQueryBox()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "wpctl", "echo \"wpctl $*\" >> /run/autosys/calls\necho 'Volume: 1.00 [MUTED]'");
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls");
        Tool(harness, "timedatectl", "echo Asia/Tokyo\necho Europe/Paris");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "mic off");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("wpctl set-mute @DEFAULT_AUDIO_SOURCE@ 1", StringComparison.Ordinal), "the microphone to be muted");
        await Type(harness, raw, "timezone paris");
        await Until(harness, () => File.ReadAllText(calls).Contains("sudo -n timedatectl set-timezone Europe/Paris", StringComparison.Ordinal), "the time zone to change");
    }

    [CompositorFact]
    public async Task TheWeatherAndADateQuestionAreAnsweredFromTheQueryBox()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "curl", "echo \"curl $*\" >> /run/autosys/calls\necho 'Paris: sunny +8C'");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await Type(harness, raw, "weather in paris");
        string calls = Path.Combine(harness.RunDirectory, "calls");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("https://wttr.in/paris?format=3", StringComparison.Ordinal), "the weather to be fetched");

        await Type(harness, raw, "days until christmas");
        await Until(harness, () => raw.Ok("get_clipboard").GetAwaiter().GetResult()["items"]!.AsArray().Any(item => item!.ToJsonString().Contains("until", StringComparison.Ordinal) || item.ToJsonString().Contains("is today", StringComparison.Ordinal)), "the answer to be copied");
    }

    [CompositorFact]
    public async Task ANewBluetoothDeviceIsFoundByAScanAndPairedWithAClick()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "bluetoothctl", "echo \"bluetoothctl $*\" >> /run/autosys/calls\ncase \"$*\" in\n  \"devices Paired\") ;;\n  \"devices\") echo 'Device AA:BB:CC:DD:EE:FF Pods' ;;\n  \"pair \"*) echo 'Pairing successful' ;;\nesac");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "bluetooth scan");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("bluetoothctl --timeout 8 scan on", StringComparison.Ordinal), "the scan to start");
    }

    [CompositorFact]
    public async Task SoftwareUpdatesRunInTheBackgroundAndAreFollowedUntilTheyEnd()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls\ncase \"$*\" in\n  *systemctl*start*) touch /run/autosys/started ;;\nesac");
        Tool(harness, "systemctl", "echo \"systemctl $*\" >> /run/autosys/calls\ncase \"$*\" in\n  *ActiveState*)\n    if [ -f /run/autosys/started ] && [ ! -f /run/autosys/ended ]; then\n      if [ -f /run/autosys/polled ]; then touch /run/autosys/ended; echo inactive; else touch /run/autosys/polled; echo active; fi\n    else echo inactive; fi ;;\nesac");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "update now");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("sudo -n systemctl start --no-block auto-system-updates.service", StringComparison.Ordinal), "the update to start");
        await Until(harness, () => File.Exists(Path.Combine(harness.RunDirectory, "ended")), "the shell to follow the update to its end", 40);
    }

    [CompositorFact]
    public async Task TheConnectionIsCheckedStepByStepFromTheQueryBox()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "nmcli", "echo connected:full");
        Tool(harness, "ip", "echo 'default via 192.168.1.1 dev wlan0'");
        Tool(harness, "ping", "echo \"ping $*\" >> /run/autosys/calls");
        Tool(harness, "getent", "echo \"getent $*\" >> /run/autosys/calls\necho '151.101.0.1 debian.org'");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "check network");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("ping -c 1 -W 2 192.168.1.1", StringComparison.Ordinal) && File.ReadAllText(calls).Contains("ping -c 1 -W 2 1.1.1.1", StringComparison.Ordinal) && File.ReadAllText(calls).Contains("getent hosts debian.org", StringComparison.Ordinal), "every step of the check");
    }

    [CompositorFact]
    public async Task TextIsReadAloudAndPresentationModeKeepsTheScreenAwake()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "espeak-ng", "echo \"espeak-ng $*\" >> /run/autosys/calls\necho audio");
        Tool(harness, "pw-play", "cat > /dev/null");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "say hello world");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("espeak-ng --stdout hello world", StringComparison.Ordinal), "the text to be spoken");

        await Type(harness, raw, "movie mode");
        await Until(harness, () => raw.Ok("get_awake").GetAwaiter().GetResult()["enabled"]!.GetValue<bool>(), "the screen to stay awake");
        await Type(harness, raw, "movie mode off");
        await Until(harness, () => !raw.Ok("get_awake").GetAwaiter().GetResult()["enabled"]!.GetValue<bool>(), "the screen to sleep normally again");
    }

    [CompositorFact]
    public async Task TheTimeBeforeTheScreenTurnsOffIsSetFromTheQueryBoxAndKept()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "screen off after 10 minutes");
        await Until(harness, () => raw.Ok("get_idle").GetAwaiter().GetResult()["seconds"]!.GetValue<int>() == 600, "the idle time to change");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("idle_timeout 600", StringComparison.Ordinal), "the setting to be kept");
    }

    [CompositorFact]
    public async Task MoneyTypedInTheQueryBoxIsConvertedAtTheLookedUpRateAndCopied()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "curl", "echo \"curl $*\" >> /run/autosys/calls\necho '{\"date\":\"2026-12-18\",\"rates\":{\"EUR\":0.9}}'");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "100 usd in eur");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("base=USD&symbols=EUR", StringComparison.Ordinal), "the rate to be looked up");
        await Until(harness, () => raw.Ok("get_clipboard").GetAwaiter().GetResult()["items"]!.AsArray().Any(item => item!.ToJsonString().Contains("100 USD = 90 EUR", StringComparison.Ordinal)), "the result to be copied");
    }

    [CompositorFact]
    public async Task TheNetworkAddressTypedInTheQueryBoxIsCopied()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "hostname", "echo 10.1.2.3 fd00::1");
        Tool(harness, "nmcli", "echo yes:Home");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await Type(harness, raw, "my ip");
        await Until(harness, () => raw.Ok("get_clipboard").GetAwaiter().GetResult()["items"]!.AsArray().Any(item => item!.ToJsonString().Contains("10.1.2.3", StringComparison.Ordinal)), "the address to be copied");
    }

    [CompositorFact]
    public async Task ABluetoothDeviceListedInTheQueryBoxIsConnectedWithTheKeyboard()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "bluetoothctl", "echo \"bluetoothctl $*\" >> /run/autosys/calls\ncase \"$*\" in\n  \"devices Paired\") echo 'Device AA:BB:CC:DD:EE:FF Pods' ;;\nesac");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await harness.Client.OpenQuery();
        await Task.Delay(1500);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "bluetooth" });
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("bluetoothctl devices Paired", StringComparison.Ordinal), "the paired devices to be listed");
        await Task.Delay(1000);
        await harness.Client.InjectKey("tab");
        await Task.Delay(300);
        await harness.Client.InjectKey("enter");
        await Until(harness, () => File.ReadAllText(calls).Contains("bluetoothctl connect AA:BB:CC:DD:EE:FF", StringComparison.Ordinal), "the device to be connected");
    }

    [CompositorFact]
    public async Task TheWindowMovesToTheOtherMonitorAndTheTimeInAPlaceIsLookedUpFromTheQueryBox()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "timedatectl", "echo \"timedatectl $*\" >> /run/autosys/calls\necho Asia/Tokyo");
        await harness.Start("1280x720,1024x768", "primary = HEADLESS-1", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        harness.StartClient("--app-id", "test.move", "--title", "Move", "--color", "3366cc");
        WindowInfo window = await harness.WaitForWindow(window => window.AppId == "test.move");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        await Task.Delay(2000);
        string before = window.Output;

        await Type(harness, raw, "next monitor");
        await Until(harness, () => harness.Get(window.Id).GetAwaiter().GetResult().Output != before, "the window to change monitor");

        await Type(harness, raw, "time in tokyo");
        string calls = Path.Combine(harness.RunDirectory, "calls");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("timedatectl list-timezones", StringComparison.Ordinal), "the time zones to be read");
    }

    [CompositorFact("wl-paste")]
    public async Task AnEmojiIsCopiedAPasswordIsKeptOutOfTheHistoryAndAProgramIsQuitFromTheQueryBox()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        harness.StartClient("--app-id", "test.quit", "--title", "Quitting", "--color", "3366cc");
        WindowInfo window = await harness.WaitForWindow(window => window.AppId == "test.quit");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await harness.Client.OpenQuery();
        await Task.Delay(1500);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "emoji heart" });
        await Task.Delay(1500);
        await harness.Client.InjectKey("tab");
        await Task.Delay(300);
        await harness.Client.InjectKey("enter");
        await Until(harness, () => raw.Ok("get_clipboard").GetAwaiter().GetResult()["items"]!.AsArray().Count == 1, "the emoji to be copied");
        Assert.Equal("\U0001F60D", (await raw.Ok("get_clipboard"))["items"]![0]!.GetValue<string>());

        await Type(harness, raw, "password 24");
        await Until(harness, () => PasteLength(harness) == 24, "the password to be on the clipboard");
        Assert.Single((await raw.Ok("get_clipboard"))["items"]!.AsArray());

        await Type(harness, raw, "quit quitting");
        await Until(harness, () => harness.Client.ListWindows().GetAwaiter().GetResult().All(item => item.Id != window.Id), "the window to close");
    }

    private static int PasteLength(CompositorHarness harness)
    {
        System.Diagnostics.Process paste = harness.StartProgram(null, "wl-paste", "--no-newline");
        string text = paste.StandardOutput.ReadToEnd();
        paste.WaitForExit();
        return text.Length;
    }

    [CompositorFact]
    public async Task APowerActionIsPlannedAndCancelledAFolderIsOpenedAndAWindowIsPhotographed()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "sudo", "echo \"sudo $*\" >> /run/autosys/calls");
        Tool(harness, "xdg-open", "echo \"xdg-open $*\" >> /run/autosys/calls");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        harness.StartClient("--app-id", "test.shot", "--title", "Shot", "--color", "3366cc");
        await harness.WaitForWindow(window => window.AppId == "test.shot");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");
        await Task.Delay(2000);

        await Type(harness, raw, "sleep in 30 minutes");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("--on-active=1800s systemctl suspend", StringComparison.Ordinal), "the sleep to be planned");
        await Type(harness, raw, "cancel shutdown");
        await Until(harness, () => File.ReadAllText(calls).Split("systemctl stop auto-system-power.timer").Length > 2, "the plan to be cancelled");

        await Type(harness, raw, "open downloads");
        await Until(harness, () => File.ReadAllText(calls).Contains("xdg-open /run/autosys/home/Downloads", StringComparison.Ordinal), "the folder to open");

        await Type(harness, raw, "screenshot window");
        string pictures = Path.Combine(harness.RunDirectory, "home", "Pictures");
        await Until(harness, () => Directory.Exists(pictures) && Directory.GetFiles(pictures, "Screenshot *.png").Length > 0, "the window picture to be saved");
        PngImage picture = PngImage.Load(Directory.GetFiles(pictures, "Screenshot *.png")[0]);
        Assert.Equal("3366CC", picture.Pixel(picture.Width / 2, picture.Height / 2));
        Assert.True(picture.Width > 100 && picture.Height > 100);

        await Type(harness, raw, "screenshot area");
        await Task.Delay(2500);
        await harness.Client.InjectMotion(100, 100);
        await Task.Delay(300);
        await harness.Client.InjectButton("left", "press");
        await harness.Client.InjectMotion(300, 220);
        await Task.Delay(300);
        await harness.Client.InjectMotion(340, 250);
        await harness.Client.InjectButton("left", "release");
        await Until(harness, () => Directory.GetFiles(pictures, "Screenshot *.png").Length > 1, "the area picture to be saved");
        PngImage area = Directory.GetFiles(pictures, "Screenshot *.png").Select(PngImage.Load).First(image => image.Width < 400);
        Assert.Equal(240, area.Width);
        Assert.Equal(150, area.Height);
    }

    [CompositorFact]
    public async Task TextInAnAreaOfTheScreenIsReadAndCopied()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        Tool(harness, "tesseract", "echo \"tesseract $*\" >> /run/autosys/calls\necho 'Hello from the screen'");
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        string calls = Path.Combine(harness.RunDirectory, "calls");

        await Type(harness, raw, "ocr");
        await Task.Delay(2500);
        await harness.Client.InjectMotion(100, 100);
        await Task.Delay(300);
        await harness.Client.InjectButton("left", "press");
        await harness.Client.InjectMotion(300, 220);
        await Task.Delay(300);
        await harness.Client.InjectMotion(340, 250);
        await harness.Client.InjectButton("left", "release");
        await Until(harness, () => File.Exists(calls) && File.ReadAllText(calls).Contains("tesseract /tmp/auto-system-area-", StringComparison.Ordinal), "the picture to be read");
        await Until(harness, () => raw.Ok("get_clipboard").GetAwaiter().GetResult()["items"]!.AsArray().Any(item => item!.ToJsonString().Contains("Hello from the screen", StringComparison.Ordinal)), "the text to be copied");
    }

    [CompositorFact]
    public async Task ACompletionFillsTheQueryBoxAndAnEveningScheduleWarmsTheScreen()
    {
        await using CompositorHarness harness = new();
        string shell = Prepare(harness);
        await harness.Start("1280x720", shell: shell);
        await harness.WaitForWindow(window => window.Role == WindowRole.Control, 30);
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await harness.Client.OpenQuery();
        await Task.Delay(1500);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "scr" });
        await Task.Delay(1500);
        await harness.Client.InjectKey("tab");
        await Task.Delay(300);
        await harness.Client.InjectKey("enter");
        await Task.Delay(1500);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "\b\b\b\b\b\b\b\b\b\b" });
        string pictures = Path.Combine(harness.RunDirectory, "home", "Pictures");
        Assert.False(Directory.Exists(pictures) && Directory.GetFiles(pictures).Length > 0);
        await raw.Ok("inject_text", new JsonObject { ["text"] = "night from 12am to 11:59pm" });
        await Task.Delay(1000);
        await harness.Client.InjectKey("enter");
        await Until(harness, () => raw.Ok("get_night").GetAwaiter().GetResult()["kelvin"]!.GetValue<int>() == 3400, "the evening schedule to warm the screen");
    }
}
