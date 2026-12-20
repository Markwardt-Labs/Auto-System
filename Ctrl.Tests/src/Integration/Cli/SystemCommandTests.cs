#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Runs the commands of System/Commands the way the image installs them: through an auto-* link and the first line of the script, with a fake compositor and fake system tools.
/// </summary>
[Trait("Category", "Slow")]
public sealed class SystemCommandTests : IAsyncLifetime
{
    private readonly string firstLine = "#!/usr/bin/env -S ctrl --runtime auto-tools --daemon";
    private readonly TemporaryFolder folder = new();
    private FakeCompositorSocket compositor = null!;
    private string[] commands = [];

    private string Bin => folder.Combine("bin");

    private string Calls => folder.Combine("calls.log");

    public Task InitializeAsync()
    {
        string source = Path.Combine(new ToolingExamples().Root, "System");
        string system = folder.Combine("System");
        foreach (string file in Directory.GetFiles(source, "*.ctrl", SearchOption.AllDirectories))
        {
            string target = Path.Combine(system, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.Copy(file, target);
            File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        foreach (string path in new[] { Bin, folder.Combine("run"), folder.Combine("work") })
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        commands = [.. Directory.GetFiles(Path.Combine(system, "Commands"), "*.ctrl").Order(StringComparer.Ordinal)];
        foreach (string command in commands)
        {
            File.CreateSymbolicLink(Path.Combine(Bin, Name(command)), command);
        }

        File.CreateSymbolicLink(Path.Combine(Bin, "ctrl"), CliBinaryTests.FindBinary());

        // Only these are on the PATH, so no test can reach the real tools of the machine.
        Tool("sudo", "echo \"sudo $*\" >> \"$CALLS\"\ncase \"$*\" in\n  *brightnessctl*info*) echo intel_backlight,backlight,500,50%,1000 ;;\nesac");
        Tool("xdg-open", "echo \"xdg-open $*\" >> \"$CALLS\"");
        Tool("id", "exit 1");
        Tool("wpctl", "echo \"wpctl $*\" >> \"$CALLS\"\ncase \"$*\" in\n  status) printf 'Audio\\n \\342\\224\\234\\342\\224\\200 Sinks:\\n  *   52. Speakers   [vol: 0.40]\\n      53. HDMI Output   [vol: 1.00]\\n' ;;\n  *) echo \"Volume: 0.40\" ;;\nesac");
        Tool("nmcli", "echo \"nmcli $*\" >> \"$CALLS\"\ncase \"$*\" in\n  *NAME,TYPE,ACTIVE*) echo Home:802-11-wireless:yes; echo 'Work VPN:vpn:no'; echo wg0:wireguard:yes ;;\n  *general*) echo connected:full ;;\n  *list*) echo '*:Home:80:WPA2'; echo ':Cafe:40:' ;;\nesac");
        Tool("lpstat", "echo 'printer Office is idle.  enabled since today'\necho 'system default destination: Office'");
        Tool("lp", "echo \"lp $*\" >> \"$CALLS\"\necho 'request id is Office-7 (1 file(s))'");
        Tool("cancel", "echo \"cancel $*\" >> \"$CALLS\"");
        Tool("bluetoothctl", "echo \"bluetoothctl $*\" >> \"$CALLS\"\ncase \"$*\" in\n  devices) echo 'Device AA:BB:CC:DD:EE:FF Headphones'; echo 'Device 11:22:33:44:55:66 Mouse' ;;\n  'devices Paired') echo 'Device AA:BB:CC:DD:EE:FF Headphones' ;;\n  'devices Connected') ;;\nesac");
        Tool("playerctl", "echo \"playerctl $*\" >> \"$CALLS\"\ncase \"$*\" in\n  status) echo Paused ;;\n  metadata*) echo 'Playing|Daft Punk|Around the World' ;;\nesac");
        Tool("env", "echo \"env $*\" >> \"$CALLS\"\ncase \"$*\" in\n  *policy*vlc) echo '  Candidate: 3.0.20' ;;\n  *policy*) echo '  Candidate: (none)' ;;\nesac");
        Tool("apt-cache", "echo \"apt-cache $*\" >> \"$CALLS\"\necho 'vlc - the media player'\necho 'libvlc-dev - headers'");
        Tool("flatpak", "echo \"flatpak $*\" >> \"$CALLS\"\ncase \"$1\" in\n  search) printf 'com.spotify.Client\\tSpotify\\tMusic\\n' ;;\n  list) printf 'com.spotify.Client\\tSpotify\\n' ;;\nesac");
        Tool("dpkg-query", "case \"$*\" in\n  *vlc) printf 'install ok installed' ;;\n  *) exit 1 ;;\nesac");
        Tool("timedatectl", "case \"$1\" in\n  show) echo Europe/Paris ;;\n  list-timezones) printf 'Asia/Tokyo\\nEurope/Paris\\n' ;;\nesac");
        Tool("fswebcam", "echo \"fswebcam $*\" >> \"$CALLS\"\nfor last; do :; done\ntouch \"$last\"");
        Tool("pw-record", "echo \"pw-record $*\" >> \"$CALLS\"\ntouch \"$CALLS.rec\" \"$1\"\nsleep 30");
        Tool("pgrep", "case \"$*\" in\n  *pw-record*) [ -f \"$CALLS.rec\" ] ;;\n  *) exit 1 ;;\nesac");
        Tool("pkill", "echo \"pkill $*\" >> \"$CALLS\"\nrm -f \"$CALLS.rec\"");
        Tool("ps", "printf '    1  0.0  9000 systemd\\n  420 55.5 800000 firefox-esr\\n  421  1.0 120000 firefox-esr\\n'");
        Tool("xdg-mime", "echo \"xdg-mime $*\" >> \"$CALLS\"\ncase \"$1\" in\n  query) echo testviewer.desktop ;;\nesac");
        Tool("df", "printf '     Avail  1B-blocks\\n 84000000000 457000000000\\n'");
        Tool("gio", "echo \"gio $*\" >> \"$CALLS\"");
        Tool("hostname", "echo test-box");
        Tool("locale", "if [ -f \"$CALLS\" ] && grep -q locale-gen \"$CALLS\"; then echo fr_FR.utf8; fi\necho C\necho de_DE.utf8\necho POSIX");
        foreach (string name in new[] { "du", "sort", "find", "grep", "xargs", "stat", "head", "sh", "ls", "mkdir", "dirname", "touch", "rm", "sleep" })
        {
            File.CreateSymbolicLink(Path.Combine(Bin, name), "/usr/bin/" + name);
        }

        compositor = new FakeCompositorSocket(folder.Combine("auto-system.sock"));
        compositor.Handler = Reply;
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await Run("ctrl", "--runtime", "auto-tools", "shutdown");
        await compositor.DisposeAsync();
        folder.Dispose();
    }

    private string Name(string command)
        => "auto-" + Path.GetFileNameWithoutExtension(command).ToLowerInvariant();

    private void Tool(string name, string body)
    {
        string path = Path.Combine(Bin, name);
        File.WriteAllText(path, $"#!/bin/sh\nCALLS='{Calls}'\n{body}\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private JsonObject Reply(JsonObject request)
        => request["cmd"]!.GetValue<string>() switch
        {
            "list_windows" => new JsonObject { ["ok"] = true, ["windows"] = new JsonArray(new JsonObject { ["id"] = 3, ["role"] = "normal", ["output"] = "A", ["width"] = 800, ["height"] = 600, ["x"] = 1, ["y"] = 2, ["app_id"] = "app", ["title"] = "Title", ["focused"] = true }) },
            "list_outputs" => new JsonObject { ["ok"] = true, ["outputs"] = new JsonArray(Monitor("A", 0), Monitor("B", 1920)) },
            "get_pointer" => new JsonObject { ["ok"] = true, ["tap_to_click"] = true, ["natural_scroll"] = false, ["left_handed"] = false, ["pointer_speed"] = 0.0, ["devices"] = 2 },
            "set_pointer" => new JsonObject { ["ok"] = true, ["devices"] = 2 },
            "get_night" => new JsonObject { ["ok"] = true, ["kelvin"] = 3400, ["supported"] = 1 },
            "set_night" => new JsonObject { ["ok"] = true, ["applied"] = 1 },
            "get_notifications" => new JsonObject { ["ok"] = true, ["items"] = new JsonArray(new JsonObject { ["title"] = "Mail", ["body"] = "Two new messages", ["time_ms"] = 1766000000000 }) },
            "get_suspend" => new JsonObject { ["ok"] = true, ["seconds"] = 900, ["always"] = false },
            "get_mode" => new JsonObject { ["ok"] = true, ["mode"] = "overview" },
            _ => new JsonObject { ["ok"] = true },
        };

    private JsonObject Monitor(string name, int x)
        => new() { ["name"] = name, ["x"] = x, ["y"] = 0, ["width"] = 1920, ["height"] = 1080, ["scale"] = 1.0, ["primary"] = x == 0, ["refresh"] = 60000, ["modes"] = new JsonArray("1920x1080@60", "1280x720@60"), ["wallpaper"] = string.Empty, ["wallpapers"] = new JsonArray("/pictures/sea.png"), ["wallpaper_interval"] = 600 };

    private async Task<CliResult> Run(string command, params string[] arguments)
    {
        ProcessStartInfo info = new(Path.Combine(Bin, command)) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder.Combine("work") };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment.Clear();
        info.Environment["PATH"] = Bin;
        info.Environment["HOME"] = folder.Combine("home");
        info.Environment["XDG_CONFIG_HOME"] = folder.Combine("config");
        info.Environment["XDG_DATA_HOME"] = folder.Combine("data");
        info.Environment["XDG_STATE_HOME"] = folder.Combine("state");
        info.Environment["XDG_CACHE_HOME"] = folder.Combine("cache");
        info.Environment["XDG_RUNTIME_DIR"] = folder.Combine("run");
        info.Environment["AUTOSYS_IPC_SOCKET"] = folder.Combine("auto-system.sock");
        info.Environment["AUTOSYS_DATA"] = folder.Combine("data");
        info.Environment["AUTOSYS_LOCALE_FILE"] = folder.Combine("locale");
        using Process process = Process.Start(info)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(60));
        await process.WaitForExitAsync(timeout.Token);
        return new CliResult(process.ExitCode, (await output).Replace("\r\n", "\n", StringComparison.Ordinal), await error);
    }

    private async Task<string> Succeed(string command, params string[] arguments)
    {
        CliResult result = await Run(command, arguments);
        Assert.True(result.Exit == 0, $"{command} {string.Join(' ', arguments)}: exit {result.Exit}\n{result.Error}{result.Output}");
        return result.Output;
    }

    private JsonObject Sent()
        => compositor.Received[^1];

    private string Called()
        => File.Exists(Calls) ? File.ReadAllText(Calls) : string.Empty;

    [Fact]
    public async Task EveryCommandHasTheSameFirstLineAndExplainsItself()
    {
        Assert.Equal(45, commands.Length);
        foreach (string command in commands)
        {
            Assert.Equal(firstLine, File.ReadLines(command).First());
            string help = await Succeed(Name(command), "--help");
            Assert.Contains($"Usage: {Name(command)}", help);
        }
    }

    [Fact]
    public async Task ACommandWithoutArgumentsRefusesThemRatherThanActing()
    {
        Assert.Equal(64, (await Run("auto-lock", "now")).Exit);
        Assert.Equal(64, (await Run("auto-status", "now")).Exit);
        Assert.DoesNotContain("lock", compositor.Commands);
    }

    [Fact]
    public async Task Windows()
    {
        Assert.Equal("3\tnormal\tA\t800x600+1+2\tapp\tTitle\tfocused\n", await Succeed("auto-windows"));
        await Succeed("auto-windows", "move", "3", "-5", "7");
        Assert.Equal("move", Sent()["cmd"]!.GetValue<string>());
        Assert.Equal(-5, Sent()["x"]!.GetValue<int>());
        await Succeed("auto-windows", "maximize", "3", "off");
        Assert.False(Sent()["value"]!.GetValue<bool>());

        CliResult number = await Run("auto-windows", "focus", "abc");
        Assert.Equal(1, number.Exit);
        Assert.Equal("auto-windows: abc is not a whole number.\n", number.Error);
        Assert.Equal(64, (await Run("auto-windows", "focus")).Exit);
    }

    [Fact]
    public async Task Monitors()
    {
        Assert.StartsWith("A\t1920x1080+0+0\tprimary\t\nB\t", await Succeed("auto-monitors"));
        Assert.Equal("1920x1080@60 *\n1280x720@60\n", await Succeed("auto-monitors", "modes", "A"));
        await Succeed("auto-monitors", "resolution", "A", "1280x720@60");
        Assert.Equal("set_output", Sent()["cmd"]!.GetValue<string>());
        Assert.Equal("1280x720@60", Sent()["mode"]!.GetValue<string>());
        await Succeed("auto-monitors", "rotate", "A", "90");
        Assert.Equal(90, Sent()["rotation"]!.GetValue<int>());
        await Succeed("auto-monitors", "arrange", "B", "left-of", "A");
        Assert.Equal(-1920, Sent()["x"]!.GetValue<int>());
        Assert.Equal("auto-monitors: There is no monitor C.\n", (await Run("auto-monitors", "modes", "C")).Error);
    }

    [Fact]
    public async Task TheAgentIsToldWhatTheComputerLooksLike()
    {
        Directory.CreateDirectory(folder.Combine("data", "context"));
        File.WriteAllText(folder.Combine("data", "context", "rules.md"), "# User rules\n\n- Call me Sam.\n");
        string script = folder.Combine("System", "State.ctrl");
        File.WriteAllText(script, "import \"Lib/Computer\" as Computer\n\napplication\n  Name: \"state\"\n\nfunction Main()\n  Print(Computer.CurrentState())\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        string state = await Succeed("ctrl", "--runtime", "auto-tools", "--daemon", script);

        Assert.Contains("Now: ", state, StringComparison.Ordinal);
        Assert.Contains("network Home 80%", state, StringComparison.Ordinal);
        Assert.Contains("Installed applications", state, StringComparison.Ordinal);
        Assert.Contains("Monitors:\n- A 1920x1080 at 0,0, scale 1", state, StringComparison.Ordinal);
        Assert.Contains("Open windows:\n- id 3: app \"Title\" on A, 800x600 at 1,2, focused", state, StringComparison.Ordinal);
        Assert.Contains("- Call me Sam.", state, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wallpaper()
    {
        Assert.Equal("A\tevery 600s\t/pictures/sea.png\nB\tevery 600s\t/pictures/sea.png\n", await Succeed("auto-wallpaper"));
        File.WriteAllBytes(folder.Combine("work", "hill.png"), [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        await Succeed("auto-wallpaper", "add", "A", "hill.png");
        Assert.Equal("add_wallpaper", Sent()["cmd"]!.GetValue<string>());
        Assert.Equal(folder.Combine("work", "hill.png"), Sent()["path"]!.GetValue<string>());
        File.WriteAllText(folder.Combine("work", "photo.jpg"), "not a picture");
        Assert.Contains("ImageMagick could not convert it", (await Run("auto-wallpaper", "add", "A", "photo.jpg")).Error);
        await Succeed("auto-wallpaper", "remove", "A", "sea.png");
        Assert.Equal("/pictures/sea.png", Sent()["path"]!.GetValue<string>());
        await Succeed("auto-wallpaper", "interval", "30");
        Assert.Equal(30, Sent()["seconds"]!.GetValue<int>());
        await Succeed("auto-wallpaper", "A", "none");
        Assert.Equal("set_wallpaper", Sent()["cmd"]!.GetValue<string>());
        Assert.Null(Sent()["path"]);
    }

    [Fact]
    public async Task ModeLockNotifyScreenshotAndInput()
    {
        Assert.Equal("overview\n", await Succeed("auto-mode"));
        await Succeed("auto-mode", "Control");
        Assert.Equal("control", Sent()["mode"]!.GetValue<string>());
        await Succeed("auto-lock");
        Assert.Equal("lock", Sent()["cmd"]!.GetValue<string>());
        await Succeed("auto-notify", "Done", "all of it");
        Assert.Equal("all of it", Sent()["body"]!.GetValue<string>());
        await Succeed("auto-notify", "Copying 40%", "--group", "copy");
        Assert.Equal("copy", Sent()["group"]!.GetValue<string>());
        Assert.Equal(folder.Combine("work", "look.png") + "\n", await Succeed("auto-screenshot", "look.png", "B"));
        Assert.Equal("B", Sent()["output"]!.GetValue<string>());
        await Succeed("auto-input", "type", "hello", "there");
        Assert.Equal("hello there", Sent()["text"]!.GetValue<string>());
        await Succeed("auto-input", "scroll", "0", "-3");
        Assert.Equal(-3, Sent()["dy"]!.GetValue<double>());
        await Succeed("auto-input", "key", "Return");
        Assert.Equal("tap", Sent()["state"]!.GetValue<string>());
    }

    [Fact]
    public async Task VolumeAndStatusReadTheLevelTheSoundToolReports()
    {
        Assert.Equal("40%\n", await Succeed("auto-volume"));
        Assert.Equal("40%\n", await Succeed("auto-volume", "70"));
        Assert.Contains("wpctl set-volume -l 1.0 @DEFAULT_AUDIO_SINK@ 70%", Called());
        await Succeed("auto-volume", "down", "10");
        Assert.Contains("wpctl set-volume @DEFAULT_AUDIO_SINK@ 10%-", Called());
        Assert.StartsWith("network\tonline Home 80%\nvolume\t40%\nbattery\t", await Succeed("auto-status"));
    }

    [Fact]
    public async Task MediaAndTheMicrophoneDriveTheirTools()
    {
        Assert.Equal("Playing: Daft Punk - Around the World\n", await Succeed("auto-media"));
        Assert.Equal("Paused\n", await Succeed("auto-media", "play-pause"));
        Assert.Contains("playerctl play-pause", Called());
        Assert.Equal("Next track\n", await Succeed("auto-media", "next"));
        Assert.Equal(1, (await Run("auto-media", "rewind")).Exit);
        Assert.Equal("Microphone is on\n", await Succeed("auto-mic", "unmute"));
        Assert.Contains("wpctl set-mute @DEFAULT_AUDIO_SOURCE@ 0", Called());
    }

    [Fact]
    public async Task BluetoothDevicesAreListedAndPairedAndSoundOutputsChosen()
    {
        Assert.Equal("AA:BB:CC:DD:EE:FF\tHeadphones\tpaired yes\tconnected no\n11:22:33:44:55:66\tMouse\tpaired no\tconnected no\n", await Succeed("auto-bluetooth"));
        Assert.Equal("pair 11:22:33:44:55:66 done\n", await Succeed("auto-bluetooth", "pair", "11:22:33:44:55:66"));
        Assert.Contains("bluetoothctl trust 11:22:33:44:55:66", Called());
        Assert.Equal(1, (await Run("auto-bluetooth", "pair", "mouse")).Exit);
        Assert.Equal("52\tSpeakers\tdefault\n53\tHDMI Output\t\n", await Succeed("auto-audio"));
        Assert.Equal("Playing through HDMI Output\n", await Succeed("auto-audio", "output", "hdmi"));
        Assert.Contains("wpctl set-default 53", Called());
        Assert.Equal("Playing through HDMI Output\n", await Succeed("auto-audio", "next"));
        Assert.Equal(1, (await Run("auto-audio", "output", "nothing")).Exit);
    }

    [Fact]
    public async Task ProgramsAreFoundInstalledAndRemovedFromDebianThenFlathub()
    {
        Assert.Equal("debian\tvlc\tthe media player\nflathub\tcom.spotify.Client\tSpotify: Music\n", await Succeed("auto-apps", "search", "vlc"));
        Assert.Equal("Installed vlc from Debian\n", await Succeed("auto-apps", "install", "vlc"));
        Assert.Contains("sudo -n env DEBIAN_FRONTEND=noninteractive apt-get install -y vlc", Called());
        Assert.Equal("Installed com.spotify.Client from Flathub\n", await Succeed("auto-apps", "install", "spotify"));
        Assert.Contains("sudo -n flatpak install -y --noninteractive flathub com.spotify.Client", Called());
        Assert.Equal("Removed vlc\n", await Succeed("auto-apps", "remove", "vlc"));
        Assert.Equal("Removed com.spotify.Client\n", await Succeed("auto-apps", "remove", "Spotify"));
        Assert.Equal(1, (await Run("auto-apps", "install", "nothing-like-it")).Exit);
        Assert.Equal(64, (await Run("auto-apps", "install")).Exit);
    }

    [Fact]
    public async Task FilesAreFoundByNameContentAndAgeAndTheDefaultProgramIsChosen()
    {
        string documents = folder.Combine("home", "Documents");
        Directory.CreateDirectory(documents);
        Directory.CreateDirectory(folder.Combine("home", ".hidden"));
        File.WriteAllText(Path.Combine(documents, "Tax 2025.txt"), "the quarterly invoice 7 total");
        File.WriteAllText(folder.Combine("home", ".hidden", "tax.txt"), "x");
        File.WriteAllText(Path.Combine(documents, "old.txt"), "old");
        File.SetLastWriteTimeUtc(Path.Combine(documents, "old.txt"), DateTime.UtcNow.AddDays(-20));
        string tax = Path.Combine(documents, "Tax 2025.txt");

        Assert.EndsWith($"\t29 B\t{tax}\n", await Succeed("auto-files", "find", "tax", "2025"), StringComparison.Ordinal);
        Assert.Equal(string.Empty, await Succeed("auto-files", "find", "nothing"));
        Assert.EndsWith($"\t29 B\t{tax}\n", await Succeed("auto-files", "contains", "invoice", "7"), StringComparison.Ordinal);
        Assert.DoesNotContain("old.txt", await Succeed("auto-files", "recent"), StringComparison.Ordinal);
        Assert.Contains("old.txt", await Succeed("auto-files", "recent", "30"), StringComparison.Ordinal);
        Assert.Equal(64, (await Run("auto-files", "find")).Exit);

        File.WriteAllText(Path.Combine(documents, "big.bin"), new string('x', 20000));
        string usage = await Succeed("auto-files", "usage", documents);
        Assert.StartsWith("84 GB free of 457 GB\n", usage, StringComparison.Ordinal);
        Assert.Contains($"\t{documents}\n", usage, StringComparison.Ordinal);
        Assert.Contains($"20 KB\t{Path.Combine(documents, "big.bin")}\n", usage, StringComparison.Ordinal);
        Assert.Equal("Moved 1 item to the trash\n", await Succeed("auto-files", "trash", Path.Combine(documents, "big.bin")));
        Assert.Contains($"gio trash -- {Path.Combine(documents, "big.bin")}", Called());
        Assert.Equal(64, (await Run("auto-files", "trash")).Exit);

        string applications = folder.Combine("home", ".local", "share", "applications");
        Directory.CreateDirectory(applications);
        File.WriteAllText(Path.Combine(applications, "testviewer.desktop"), "[Desktop Entry]\nType=Application\nName=Test Viewer\nMimeType=application/x-autotest;\n");
        Assert.Equal("application/x-autotest: Test Viewer\ncan open it: Test Viewer\n", await Succeed("auto-default", "application/x-autotest"));
        Assert.Equal("application/x-autotest now opens with Test Viewer\n", await Succeed("auto-default", "application/x-autotest", "viewer"));
        Assert.Contains("xdg-mime default testviewer.desktop application/x-autotest", Called());
        Assert.Equal(1, (await Run("auto-default", "application/x-autotest", "nothing")).Exit);
    }

    [Fact]
    public async Task VpnsAreListedSwitchedAndImported()
    {
        Assert.Equal("Work VPN\toff\nwg0\tconnected\n", await Succeed("auto-vpn"));
        Assert.Equal("Work VPN connected\n", await Succeed("auto-vpn", "on", "work"));
        Assert.Contains("nmcli connection up id Work VPN", Called());
        Assert.Equal("wg0 off\n", await Succeed("auto-vpn", "off", "wg0"));
        Assert.Equal(1, (await Run("auto-vpn", "on", "office")).Exit);
        string file = folder.Combine("work", "office.conf");
        File.WriteAllText(file, "[Interface]\n");
        Assert.Equal("Added office\n", await Succeed("auto-vpn", "import", file));
        Assert.Contains($"sudo -n nmcli connection import type wireguard file {file}", Called());
        Assert.Equal(1, (await Run("auto-vpn", "import", folder.Combine("work", "notes.txt"))).Exit);
        Assert.Equal(64, (await Run("auto-vpn", "on")).Exit);
    }

    [Fact]
    public async Task TheTimeZoneIsShownAndSetByPlace()
    {
        Assert.Equal("Europe/Paris\n", await Succeed("auto-timezone"));
        Assert.Equal("Asia/Tokyo\n", await Succeed("auto-timezone", "tokyo"));
        Assert.Contains("sudo -n timedatectl set-timezone Asia/Tokyo", Called());
        Assert.Equal(1, (await Run("auto-timezone", "atlantis")).Exit);
    }

    [Fact]
    public async Task ThePhotoAndTheVoiceRecordingAreSavedInTheFoldersOfTheUser()
    {
        string photo = (await Succeed("auto-capture", "photo")).Trim();
        Assert.StartsWith("Pictures/Photo ", photo, StringComparison.Ordinal);
        Assert.True(File.Exists(folder.Combine("home", photo)));
        Assert.Contains("fswebcam -q --no-banner -r 1280x720 -S 10", Called());

        string voice = (await Succeed("auto-capture", "audio")).Trim();
        Assert.StartsWith("Music/Voice ", voice, StringComparison.Ordinal);
        Assert.Equal(1, (await Run("auto-capture", "audio")).Exit);
        Assert.Equal(voice, (await Succeed("auto-capture", "stop")).Trim());
        Assert.Contains("pkill -INT -x pw-record", Called());
        Assert.Equal(1, (await Run("auto-capture", "stop")).Exit);
    }

    [Fact]
    public async Task EmptyListsSaySoInsteadOfPrintingNothing()
    {
        Assert.Equal("Nothing was copied yet.\n", await Succeed("auto-clipboard", "history"));
    }

    [Fact]
    public async Task ProcessesAreRankedAndEndedByNameOrNumber()
    {
        Assert.Equal("1\t0.0%\t9 MB\tsystemd\n420\t55.5%\t800 MB\tfirefox-esr\n421\t1.0%\t120 MB\tfirefox-esr\n", await Succeed("auto-processes"));
        Assert.StartsWith("1\t0.0%", await Succeed("auto-processes", "memory"), StringComparison.Ordinal);
        Assert.Equal("Asked to end 2 processes: firefox-esr 420, firefox-esr 421\n", await Succeed("auto-processes", "end", "firefox"));
        Assert.Contains("sudo -n kill -TERM 421", Called());
        Assert.Equal("Ended 1 process: firefox-esr 420\n", await Succeed("auto-processes", "kill", "420"));
        Assert.Contains("sudo -n kill -KILL 420", Called());
        Assert.Equal(1, (await Run("auto-processes", "end", "systemd")).Exit);
        Assert.Equal(1, (await Run("auto-processes", "end", "1")).Exit);
        Assert.Equal(64, (await Run("auto-processes", "end")).Exit);
    }

    [Fact]
    public async Task AnUnusedComputerCanBeToldToSuspendByItself()
    {
        Assert.Equal("The computer suspends 15 minutes after the screen went dark, only on battery\n", await Succeed("auto-power", "idle-suspend"));
        Assert.Equal("The computer suspends 5 minutes after the screen went dark.\n", await Succeed("auto-power", "idle-suspend", "5", "always"));
        JsonObject sent = Sent();
        Assert.Equal("set_suspend", sent["cmd"]!.GetValue<string>());
        Assert.Equal(300, sent["seconds"]!.GetValue<int>());
        Assert.True(sent["always"]!.GetValue<bool>());
        Assert.Contains("suspend_timeout", Called());
        Assert.Equal("The computer no longer suspends by itself.\n", await Succeed("auto-power", "idle-suspend", "off"));
        Assert.Equal(64, (await Run("auto-power", "idle-suspend", "5", "never")).Exit);
    }

    [Fact]
    public async Task MissedNotificationsAreListedAndForgotten()
    {
        string listed = await Succeed("auto-notifications");
        Assert.EndsWith("\tMail\tTwo new messages\n", listed, StringComparison.Ordinal);
        await Succeed("auto-notifications", "clear");
        Assert.Equal("clear_notifications", Sent()["cmd"]!.GetValue<string>());
        Assert.Equal(64, (await Run("auto-notifications", "burn")).Exit);
    }

    [Fact]
    public async Task WindowsAreFoundSwitchedToAndClosedByName()
    {
        Assert.Equal("3\tnormal\tA\t800x600+1+2\tapp\tTitle\tfocused\n", await Succeed("auto-windows", "find", "tit"));
        Assert.Equal(string.Empty, await Succeed("auto-windows", "find", "nothing"));
        Assert.Equal("Switched to Title\n", await Succeed("auto-windows", "switch", "title"));
        Assert.Equal("focus", Sent()["cmd"]!.GetValue<string>());
        Assert.Equal("Asked 1 window to close\n", await Succeed("auto-windows", "quit", "app"));
        Assert.Equal("close", Sent()["cmd"]!.GetValue<string>());
        Assert.Equal(1, (await Run("auto-windows", "switch", "gimp")).Exit);
    }

    [Fact]
    public async Task RadiosAndDoNotDisturbAreSwitched()
    {
        Assert.Equal("wifi off\n", await Succeed("auto-radio", "wifi", "off"));
        Assert.Contains("nmcli radio wifi off", Called());
        Assert.Equal(64, (await Run("auto-radio", "wifi", "sideways")).Exit);
        Assert.Equal("Notifications are shown again\n", await Succeed("auto-quiet", "off"));
        Assert.Equal("set_quiet", Sent()["cmd"]!.GetValue<string>());
        Assert.Equal("Quiet until you turn it off\n", await Succeed("auto-quiet", "on"));
    }

    [Fact]
    public async Task BrightnessUsesTheBacklightTool()
    {
        Assert.Equal("50%\n", await Succeed("auto-brightness"));
        await Succeed("auto-brightness", "up");
        Assert.Contains("sudo -n brightnessctl --quiet set 10%+", Called());
        await Succeed("auto-brightness", "30");
        Assert.Contains("sudo -n brightnessctl --quiet set 30%", Called());
        await Succeed("auto-brightness", "0");
        Assert.Contains("sudo -n brightnessctl --quiet set 1%", Called());
        Assert.Equal(1, (await Run("auto-brightness", "bright")).Exit);
    }

    [Fact]
    public async Task TheComputerIsNamedAndBadNamesAreRefused()
    {
        Assert.Equal("test-box\n", await Succeed("auto-hostname"));
        Assert.Equal("The computer is now called living-room\n", await Succeed("auto-hostname", "Living-Room"));
        Assert.Contains("sudo -n hostnamectl set-hostname living-room", Called());
        Assert.Contains("sudo -n sh -c", Called());
        Assert.Equal(1, (await Run("auto-hostname", "bad name")).Exit);
        Assert.Equal(64, (await Run("auto-hostname", "a", "b")).Exit);
    }

    [Fact]
    public async Task LanguageIsReadListedAndChangedAndGeneratedWhenMissing()
    {
        Assert.Equal("C.UTF-8\n", await Succeed("auto-language"));
        Assert.Equal("de_DE.utf8\n", await Succeed("auto-language", "list"));
        Assert.Equal("Language set to de_DE.UTF-8\n", await Succeed("auto-language", "de"));
        Assert.Contains("sudo -n localectl set-locale LANG=de_DE.UTF-8", Called());
        Assert.DoesNotContain("locale-gen", Called(), StringComparison.Ordinal);
        Assert.Equal("Language set to fr_FR.UTF-8\n", await Succeed("auto-language", "fr"));
        Assert.Contains("sudo -n locale-gen", Called());
        File.WriteAllText(folder.Combine("locale"), "LANG=fr_FR.UTF-8\n");
        Assert.Equal("fr_FR.UTF-8\n", await Succeed("auto-language"));
        Assert.Equal(1, (await Run("auto-language", "de;rm")).Exit);
        Assert.Equal(64, (await Run("auto-language", "a", "b")).Exit);
    }

    [Fact]
    public async Task KeyboardChangesTheLayoutAtOnceAndKeepsItForTheNextStart()
    {
        Assert.Equal("\t\t\n", await Succeed("auto-keyboard"));
        Assert.Equal("de\n", await Succeed("auto-keyboard", "de", "nodeadkeys"));
        Assert.Equal("set_keyboard", compositor.Received.Last(request => request["cmd"]!.GetValue<string>() != "get_keyboard")["cmd"]!.GetValue<string>());
        Assert.Contains("sudo -n sh -c", Called());
        Assert.Contains("de nodeadkeys", Called());
        Assert.Equal(1, (await Run("auto-keyboard", "de;rm", "")).Exit);
    }

    [Fact]
    public async Task NightShowsTheTemperatureAndSetsItWithinTheLimits()
    {
        Assert.Equal("3400\t1\n", await Succeed("auto-night"));
        Assert.Equal("1\n", await Succeed("auto-night", "2800"));
        Assert.Equal(2800, compositor.Received.Last(request => request["cmd"]!.GetValue<string>() == "set_night")["kelvin"]!.GetValue<int>());
        await Succeed("auto-night", "100");
        Assert.Equal(1500, compositor.Received.Last(request => request["cmd"]!.GetValue<string>() == "set_night")["kelvin"]!.GetValue<int>());
        Assert.Equal(64, (await Run("auto-night", "warm")).Exit);
    }

    [Fact]
    public async Task AwakeKeepsTheScreenOnForAWhileLetsItSleepAndBlanksIt()
    {
        Assert.Equal("on\n", await Succeed("auto-awake", "on", "30"));
        JsonObject kept = compositor.Received.Last(request => request["cmd"]!.GetValue<string>() == "set_awake");
        Assert.True(kept["enabled"]!.GetValue<bool>());
        Assert.Equal(1800, kept["seconds"]!.GetValue<int>());
        await Succeed("auto-awake", "off");
        Assert.False(compositor.Received.Last(request => request["cmd"]!.GetValue<string>() == "set_awake")["enabled"]!.GetValue<bool>());
        await Succeed("auto-awake", "blank");
        Assert.Equal("blank_screens", compositor.Received.Last()["cmd"]!.GetValue<string>());
        Assert.Equal(1, (await Run("auto-awake", "sideways")).Exit);
    }

    [Fact]
    public async Task PointerShowsTheSettingsAndChangesOneAtOnceAndForTheNextStart()
    {
        Assert.StartsWith("tap_to_click\ttrue\n", await Succeed("auto-pointer"));
        Assert.Equal("natural_scroll\ttrue\n", await Succeed("auto-pointer", "natural_scroll", "true"));
        JsonObject sent = compositor.Received.Last(request => request["cmd"]!.GetValue<string>() == "set_pointer");
        Assert.True(sent["natural_scroll"]!.GetValue<bool>());
        Assert.Contains("natural_scroll true", Called());
        Assert.Equal(1, (await Run("auto-pointer", "colour", "red")).Exit);
        Assert.Equal(1, (await Run("auto-pointer", "pointer_speed", "fast")).Exit);
    }

    [Fact]
    public async Task OpenHandsAFileOrAnAddressToTheSystemsProgram()
    {
        File.WriteAllText(folder.Combine("work", "report.pdf"), "pdf");
        Assert.Equal($"Opening {folder.Combine("work", "report.pdf")}\n", await Succeed("auto-open", "report.pdf"));
        await Succeed("auto-open", "https://example.org/page");
        Assert.Equal(folder.Combine("work", "report.pdf"), Called().Split('\n').First(line => line.StartsWith("xdg-open", StringComparison.Ordinal))["xdg-open ".Length..]);
        Assert.Contains("xdg-open https://example.org/page", Called(), StringComparison.Ordinal);
        Assert.Equal(1, (await Run("auto-open", "missing.pdf")).Exit);
    }

    [Fact]
    public async Task PrintListsPrintsAndManagesThePrinters()
    {
        Assert.Equal("Office\tidle\tdefault\n", await Succeed("auto-print"));
        Assert.Equal("Office-7\n", await Succeed("auto-print", "file", "/tmp/a.pdf"));
        Assert.Contains("lp /tmp/a.pdf", Called());
        await Succeed("auto-print", "file", "/tmp/a.pdf", "Office");
        Assert.Contains("lp -d Office /tmp/a.pdf", Called());
        await Succeed("auto-print", "add", "Home", "ipp://h/ipp/print");
        Assert.Contains("sudo -n lpadmin -p Home -E -v ipp://h/ipp/print -m everywhere", Called());
        await Succeed("auto-print", "default", "Home");
        Assert.Contains("sudo -n lpadmin -d Home", Called());
        await Succeed("auto-print", "cancel");
        Assert.Contains("cancel -a", Called());
        Assert.Equal(64, (await Run("auto-print", "sideways")).Exit);
    }

    [Fact]
    public async Task WifiAndPowerUseTheSystemTools()
    {
        Assert.Equal("* Home\t80%\tsecured\n  Cafe\t40%\topen\n", await Succeed("auto-wifi"));
        Assert.Equal("connected\n", await Succeed("auto-wifi", "connect", "Cafe", "secret"));
        Assert.Contains("nmcli device wifi connect Cafe password secret", Called());
        await Succeed("auto-power", "reboot");
        Assert.Contains("sudo -n systemctl reboot", Called());
        Assert.Equal("auto-power: The power action must be poweroff, reboot or suspend.\n", (await Run("auto-power", "sleep")).Error);
    }
}
