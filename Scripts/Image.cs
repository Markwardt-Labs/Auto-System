// Builds the bootable Auto System disk image (.build/image/auto-system.raw and .vdi) from Debian trixie `main`
// only: mmdebstrap root file system, the compositor, the ctrl runtime with the System scripts (the shell and the auto-* commands), the rescue app and the files under Image/rootfs, then a
// GPT disk with an EFI system partition and GRUB. With --test it boots a copy of the image headlessly in VirtualBox (a
// throwaway VM that is deleted afterwards), waits for the shell's first-run screen, and drives it with keys,
// saving screenshots to .build/image/test/. Needs passwordless sudo, mmdebstrap, rsync, sgdisk, losetup and
// VirtualBox; build the compositor first with Scripts/Compositor.cs. Options: --test, --rebuild-rootfs,
// --out DIR (build somewhere other than .build/image), --size 10G, --debug (journal to the serial console), --keep-vm, --skip-artifacts (do not republish ctrl), --only-test (boot the existing image without rebuilding), --fresh (forget all progress), --budget SECONDS.
// The build is resumable: each step records itself in .build/image/state/, and the script stops with exit code 75
// after the time budget (default 240 seconds) so a long build can be driven in short runs; run it again to continue.
// File-based app (dotnet run) - run from the repo root, e.g. `dotnet run Scripts/Image.cs -- --test`.

using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

string repo = Directory.GetCurrentDirectory();
string outDir = args.Contains("--out") ? Path.GetFullPath(args[Array.IndexOf(args, "--out") + 1]) : Path.Combine(repo, ".build", "image");
string rootfs = Path.Combine(outDir, "rootfs");
string raw = Path.Combine(outDir, "auto-system.raw");
string vdi = Path.Combine(outDir, "auto-system.vdi");
bool runTest = args.Contains("--test");
bool debug = args.Contains("--debug");
bool keepVm = args.Contains("--keep-vm");
string size = args.Contains("--size") ? args[Array.IndexOf(args, "--size") + 1] : "10G";
Directory.CreateDirectory(outDir);

string stateDir = Path.Combine(outDir, "state");
Directory.CreateDirectory(stateDir);
if (args.Contains("--fresh") || args.Contains("--rebuild-rootfs"))
{
    foreach (string marker in Directory.GetFiles(stateDir))
    {
        File.Delete(marker);
    }
}

Stopwatch clock = Stopwatch.StartNew();
int budget = args.Contains("--budget") ? int.Parse(args[Array.IndexOf(args, "--budget") + 1]) : 240;

string[] baseSet = ["ca-certificates", "systemd", "systemd-sysv", "udev", "dbus", "sudo", "login", "passwd", "adduser", "util-linux", "mount", "procps", "kmod", "e2fsprogs", "dosfstools", "less", "locales", "iproute2", "iputils-ping"];
(string Name, string[] Packages)[] groups =
[
    ("boot", ["linux-image-amd64", "initramfs-tools", "grub-efi-amd64-bin", "grub-common", "grub2-common"]),
    ("grub-install", ["grub2-common"]),
    ("connectivity", ["network-manager-config-connectivity-debian"]),
    ("wayland", ["libwayland-cursor0", "libwayland-egl1", "libglib2.0-0t64"]),
    ("system", ["dbus-user-session", "libpam-systemd", "network-manager", "wpasupplicant", "curl", "unzip", "tmux", "nano", "pciutils", "usbutils"]),
    ("splash", ["plymouth", "kbd"]),
    ("rescue", ["foot"]),
    ("graphics", ["xwayland", "libwlroots-0.18", "libseat1", "libinput10", "libxkbcommon0", "xkb-data", "libgbm1", "libegl1", "libgles2", "libgl1-mesa-dri", "libvulkan1", "mesa-vulkan-drivers", "libdrm2"]),
    ("libraries", ["libcairo2", "libpango-1.0-0", "libpangocairo-1.0-0", "libjson-c5", "libpixman-1-0", "libwayland-server0", "libwayland-client0", "fonts-dejavu-core", "adwaita-icon-theme", "libfontconfig1", "libfreetype6", "libicu76", "libssl3t64", "libstdc++6", "zlib1g"]),
];

try
{
    if (args.Contains("--only-test"))
    {
        return await BootTest();
    }

    if (!args.Contains("--skip-artifacts"))
    {
        Step("artifacts", BuildArtifacts, always: true);
    }

    Step("base", BuildBase);
    foreach ((string name, string[] packages) in groups)
    {
        Step("packages-" + name, () => InstallPackages(packages));
    }

    Step("overlay", InstallOverlay, always: true);
    Step("disk", CreateDisk, always: true);
    Step("vdi", ConvertToVdi, always: true);
    Log($"Image ready: {vdi}");
    return runTest ? await BootTest() : 0;
}
catch (StopException stop)
{
    Console.Error.WriteLine(stop.Message);
    return stop.Code;
}

void Step(string name, Action action, bool always = false)
{
    string marker = Path.Combine(stateDir, name);
    if (!always && File.Exists(marker))
    {
        return;
    }

    if (clock.Elapsed.TotalSeconds > budget)
    {
        throw new StopException(75, $"Time budget used up before step {name}. Run the script again to continue.");
    }

    Log($"== {name}");
    action();
    File.WriteAllText(marker, DateTime.UtcNow.ToString("O"));
}

void ConvertToVdi()
{
    if (File.Exists(vdi))
    {
        File.Delete(vdi);
    }

    Run("VBoxManage", "convertfromraw", raw, vdi, "--format", "VDI");
}

void InstallPackages(string[] names)
{
    WithMounts(() =>
    {
        Run("sudo", "-n", "chroot", rootfs, "env", "DEBIAN_FRONTEND=noninteractive", "apt-get", "update");
        Run("sudo", ["-n", "chroot", rootfs, "env", "DEBIAN_FRONTEND=noninteractive", "apt-get", "install", "-y", "--no-install-recommends", .. names]);
    });
}

void WithMounts(Action action)
{
    List<string> mounted = [];
    try
    {
        Run("sudo", "-n", "cp", "/etc/resolv.conf", Path.Combine(rootfs, "etc", "resolv.conf"));
        foreach (string bind in new[] { "dev", "dev/pts", "proc", "sys" })
        {
            Run("sudo", "-n", "mount", "--bind", "/" + bind, Path.Combine(rootfs, bind));
            mounted.Add(Path.Combine(rootfs, bind));
        }

        WriteAsRoot(Path.Combine(rootfs, "usr", "sbin", "policy-rc.d"), "#!/bin/sh\nexit 101\n");
        Run("sudo", "-n", "chmod", "755", Path.Combine(rootfs, "usr", "sbin", "policy-rc.d"));
        action();
    }
    finally
    {
        Quiet("sudo", "-n", "rm", "-f", Path.Combine(rootfs, "usr", "sbin", "policy-rc.d"));
        for (int i = mounted.Count - 1; i >= 0; i--)
        {
            Quiet("sudo", "-n", "umount", mounted[i]);
        }
    }
}

void BuildArtifacts()
{
    if (!File.Exists(Path.Combine(repo, ".build", "cbuild", "auto-system-compositor")))
    {
        Fail("The compositor is not built. Run `dotnet run Scripts/Compositor.cs` first.");
    }

    Run("dotnet", "publish", "Ctrl/Ctrl.csproj", "-c", "Release", "-r", "linux-x64", "-o", ".build/ctrl-publish");
    Run("dotnet", "publish", "Rescue/Rescue.csproj", "-c", "Release", "-r", "linux-x64", "-o", ".build/rescue-publish");
}

void BuildBase()
{
    if (Directory.Exists(rootfs))
    {
        Run("sudo", "-n", "rm", "-rf", rootfs);
    }

    string keys = Path.Combine(Path.GetTempPath(), "autosys-debkeys");
    Directory.CreateDirectory(keys);
    if (Directory.GetFiles(keys, "*.gpg").Length == 0)
    {
        string download = Path.Combine(Path.GetTempPath(), "autosys-debkeyring-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(download);
        string index = Capture("curl", "-s", "http://deb.debian.org/debian/pool/main/d/debian-archive-keyring/");
        string package = Regex.Matches(index, @"debian-archive-keyring_[0-9.]+_all\.deb").Select(m => m.Value).Distinct().Order().Last();
        Run("curl", "-s", "-o", Path.Combine(download, package), $"http://deb.debian.org/debian/pool/main/d/debian-archive-keyring/{package}");
        Run("dpkg-deb", "-x", Path.Combine(download, package), download);
        foreach (string key in Directory.GetFiles(Path.Combine(download, "usr", "share", "keyrings"), "*.gpg"))
        {
            File.Copy(key, Path.Combine(keys, Path.GetFileName(key)), overwrite: true);
        }
    }

    Log("Building the base file system with mmdebstrap (Debian main only).");
    Run("sudo", "-n", "mmdebstrap", $"--keyring={keys}", "--variant=minbase", "--components=main", $"--include={string.Join(',', baseSet)}", "trixie", rootfs, "http://deb.debian.org/debian");
}

void InstallOverlay()
{
    Log("Installing the Auto System files.");
    foreach (string owned in new[] { "setup", "guides", "firefox-signin" })
    {
        Run("sudo", "-n", "rm", "-rf", Path.Combine(rootfs, "usr", "share", "auto-system", owned));
    }

    Run("sudo", "-n", "rsync", "-a", "--chown=root:root", Path.Combine(repo, "Image", "rootfs") + "/", rootfs + "/");
    Run("sudo", "-n", "install", "-D", "-m", "755", Path.Combine(repo, ".build", "cbuild", "auto-system-compositor"), Path.Combine(rootfs, "usr", "bin", "auto-system-compositor"));
    Run("sudo", "-n", "install", "-D", "-m", "755", Path.Combine(repo, ".build", "cbuild", "auto-system-notifyd"), Path.Combine(rootfs, "usr", "bin", "auto-system-notifyd"));
    Run("sudo", "-n", "install", "-D", "-m", "755", Path.Combine(repo, ".build", "ctrl-publish", "ctrl"), Path.Combine(rootfs, "usr", "bin", "ctrl"));
    Run("sudo", "-n", "install", "-D", "-m", "755", Path.Combine(repo, ".build", "rescue-publish", "auto-rescue"), Path.Combine(rootfs, "usr", "bin", "auto-rescue"));
    string systemTarget = Path.Combine(rootfs, "usr", "share", "auto-system", "System");
    Run("sudo", "-n", "rm", "-rf", systemTarget);
    Run("sudo", "-n", "mkdir", "-p", systemTarget);
    Run("sudo", "-n", "cp", "-a", Path.Combine(repo, "System") + "/.", systemTarget);
    Run("sudo", "-n", "chown", "-R", "root:root", systemTarget);
    Run("sudo", "-n", "chmod", "-R", "go-w", systemTarget);
    // Each script of System/Commands is the command auto-<name>; the links of an earlier build are removed first.
    Run("sudo", "-n", "find", Path.Combine(rootfs, "usr", "bin"), "-maxdepth", "1", "(", "-name", "autoctl", "-o", "-lname", "/usr/share/auto-system/System/Commands/*", ")", "-delete");
    foreach (string script in Directory.GetFiles(Path.Combine(repo, "System", "Commands"), "*.ctrl"))
    {
        string installed = $"/usr/share/auto-system/System/Commands/{Path.GetFileName(script)}";
        Run("sudo", "-n", "chmod", "755", rootfs + installed);
        Run("sudo", "-n", "ln", "-s", installed, Path.Combine(rootfs, "usr", "bin", "auto-" + Path.GetFileNameWithoutExtension(script).ToLowerInvariant()));
    }

    // The scripts as shipped stay with root, for the rescue app to compare with and to restore.
    string factory = Path.Combine(rootfs, "usr", "share", "auto-system", "factory");
    Run("sudo", "-n", "rm", "-rf", factory);
    Run("sudo", "-n", "cp", "-a", systemTarget, factory);
    Run("sudo", "-n", "install", "-D", "-m", "644", Path.Combine(repo, "THIRD-PARTY-NOTICES.txt"), Path.Combine(rootfs, "usr", "share", "doc", "auto-system", "THIRD-PARTY-NOTICES.txt"));
    Run("sudo", "-n", "install", "-D", "-m", "644", Path.Combine(repo, "LICENSE"), Path.Combine(rootfs, "usr", "share", "doc", "auto-system", "LICENSE"));
    Run("sudo", "-n", "chmod", "755", Path.Combine(rootfs, "usr", "libexec", "auto-system", "start-compositor"));
    Run("sudo", "-n", "chmod", "-R", "a+x", Path.Combine(rootfs, "usr", "libexec", "auto-system"), Path.Combine(rootfs, "etc", "grub.d"), Path.Combine(rootfs, "usr", "local", "sbin"));
    Run("sudo", "-n", "chmod", "440", Path.Combine(rootfs, "etc", "sudoers.d", "auto-system"));
    Run("sudo", "-n", "chroot", rootfs, "sh", "-c", "id agent >/dev/null 2>&1 || useradd --create-home --shell /bin/bash --groups video,render,audio,input agent; passwd -l agent >/dev/null; id apps >/dev/null 2>&1 || useradd --create-home --shell /bin/bash --groups video,render,audio,input apps; passwd -l apps >/dev/null; passwd -l root >/dev/null; mkdir -p /var/lib/systemd/linger && touch /var/lib/systemd/linger/apps");
    // The live scripts belong to the account of the shell and its agent, who may change them at any time.
    Run("sudo", "-n", "chroot", rootfs, "chown", "-R", "agent:agent", "/usr/share/auto-system/System");
    string ctrlConfiguration = Path.Combine(rootfs, "home", "agent", ".config", "ctrl");
    Run("sudo", "-n", "mkdir", "-p", ctrlConfiguration);
    WriteAsRoot(Path.Combine(ctrlConfiguration, "config.json"), "{\"trustedDirs\":[{\"path\":\"/usr/share/auto-system/System\",\"system\":true,\"maximumPermissions\":[\"Shell\",\"ReadFiles\",\"WriteFiles\",\"RunScripts\",\"ClipboardRead\",\"ClipboardWrite\",\"Environment\",\"Network\",\"Dbus\",\"ReadWindows\",\"ControlWindows\",\"ControlInput\",\"CaptureScreen\",\"GlobalHotkeys\",\"ReadProcesses\",\"Power\",\"Compositor\",\"Agents\"]}]}\n");
    Run("sudo", "-n", "chroot", rootfs, "chown", "-R", "agent:agent", "/home/agent/.config");
    WriteAsRoot(Path.Combine(rootfs, "etc", "hostname"), "auto-system\n");
    WriteAsRoot(Path.Combine(rootfs, "etc", "hosts"), "127.0.0.1 localhost\n127.0.1.1 auto-system\n::1 localhost ip6-localhost ip6-loopback\n");
    WriteAsRoot(Path.Combine(rootfs, "etc", "default", "locale"), "LANG=C.UTF-8\n");
    WriteAsRoot(Path.Combine(rootfs, "usr", "lib", "os-release"), "PRETTY_NAME=\"Auto System\"\nNAME=\"Auto System\"\nID=auto-system\nID_LIKE=debian\nVERSION_ID=\"0.1\"\nHOME_URL=\"https://github.com/Markwardt-Labs/Auto-System\"\n");
    foreach (string service in new[] { "auto-system.service", "auto-system-setup-dirs.service", "auto-system-graphics-guard.service", "auto-system-console.service", "auto-system-script-history.service", "auto-system-rescue.service", "NetworkManager.service" })
    {
        Run("sudo", "-n", "systemctl", $"--root={rootfs}", "enable", service);
    }

    Run("sudo", "-n", "systemctl", $"--root={rootfs}", "set-default", "graphical.target");
    foreach (string tty in new[] { "tty1", "tty2", "tty3", "tty4", "tty5", "tty6" })
    {
        Run("sudo", "-n", "systemctl", $"--root={rootfs}", "mask", $"getty@{tty}.service");
    }

    Run("sudo", "-n", "systemctl", $"--root={rootfs}", "mask", "serial-getty@ttyS0.service");
    Run("sudo", "-n", "mkdir", "-p", Path.Combine(rootfs, "var", "log", "journal"));
    Run("sudo", "-n", "rm", "-rf", Path.Combine(rootfs, "var", "lib", "apt", "lists"));
    Run("sudo", "-n", "mkdir", "-p", Path.Combine(rootfs, "var", "lib", "apt", "lists", "partial"));
}

void CreateDisk()
{
    if (File.Exists(raw))
    {
        File.Delete(raw);
    }

    Run("truncate", "-s", size, raw);
    Run("sudo", "-n", "sgdisk", "-n", "1:0:+512M", "-t", "1:EF00", "-c", "1:ESP", "-n", "2:0:0", "-t", "2:8300", "-c", "2:root", raw);
    string loop = Capture("sudo", "-n", "losetup", "--find", "--show", "--partscan", raw).Trim();
    string mount = Path.Combine(outDir, "mnt");
    Directory.CreateDirectory(mount);
    List<Action> cleanup = [];
    try
    {
        cleanup.Add(() => Quiet("sudo", "-n", "losetup", "-d", loop));
        for (int i = 0; i < 50 && !File.Exists(loop + "p2"); i++)
        {
            Thread.Sleep(200);
        }

        Run("sudo", "-n", "mkfs.vfat", "-F", "32", "-n", "ESP", loop + "p1");
        Run("sudo", "-n", "mkfs.ext4", "-q", "-L", "autosys-root", loop + "p2");
        Run("sudo", "-n", "mount", loop + "p2", mount);
        cleanup.Add(() => Quiet("sudo", "-n", "umount", mount));
        Run("sudo", "-n", "mkdir", "-p", Path.Combine(mount, "boot", "efi"));
        Run("sudo", "-n", "mount", loop + "p1", Path.Combine(mount, "boot", "efi"));
        cleanup.Add(() => Quiet("sudo", "-n", "umount", Path.Combine(mount, "boot", "efi")));
        Run("sudo", "-n", "rsync", "-aHAXx", "--exclude=/boot/efi/*", rootfs + "/", mount + "/");

        string rootUuid = Capture("sudo", "-n", "blkid", "-s", "UUID", "-o", "value", loop + "p2").Trim();
        string espUuid = Capture("sudo", "-n", "blkid", "-s", "UUID", "-o", "value", loop + "p1").Trim();
        WriteAsRoot(Path.Combine(mount, "etc", "fstab"), $"UUID={rootUuid} / ext4 errors=remount-ro 0 1\nUUID={espUuid} /boot/efi vfat umask=0077 0 2\n");
        string cmdline = debug
            ? "quiet console=tty0 console=ttyS0,115200 systemd.journald.forward_to_console=1"
            : "quiet splash loglevel=3 systemd.show_status=auto rd.systemd.show_status=auto plymouth.ignore-serial-consoles vt.global_cursor_default=0 console=tty0 console=ttyS0,115200";
        WriteAsRoot(Path.Combine(mount, "etc", "default", "grub"), $"GRUB_DEFAULT=0\nGRUB_TIMEOUT=1\nGRUB_TIMEOUT_STYLE=hidden\nGRUB_DISTRIBUTOR=\"Auto System\"\nGRUB_CMDLINE_LINUX_DEFAULT=\"{cmdline}\"\nGRUB_CMDLINE_LINUX=\"\"\nGRUB_DISABLE_OS_PROBER=true\nGRUB_TERMINAL=console\n");

        foreach (string bind in new[] { "dev", "dev/pts", "proc", "sys" })
        {
            Run("sudo", "-n", "mount", "--bind", "/" + bind, Path.Combine(mount, bind));
            cleanup.Add(() => Quiet("sudo", "-n", "umount", Path.Combine(mount, bind)));
        }

        Run("sudo", "-n", "chroot", mount, "update-initramfs", "-u", "-k", "all");
        Run("sudo", "-n", "chroot", mount, "grub-install", "--target=x86_64-efi", "--efi-directory=/boot/efi", "--removable", "--no-nvram", "--no-floppy");
        Run("sudo", "-n", "chroot", mount, "/usr/local/sbin/update-grub");
        Run("sync");
    }
    finally
    {
        for (int i = cleanup.Count - 1; i >= 0; i--)
        {
            cleanup[i]();
        }
    }
}

async Task<int> BootTest()
{
    string testDir = Path.Combine(outDir, "test");
    Directory.CreateDirectory(testDir);
    string name = "AutoSystem-Test-" + Guid.NewGuid().ToString("N")[..8];
    string baseFolder = Path.Combine(outDir, "vbox");
    string serial = Path.Combine(testDir, "serial.log");
    int failures = 0;
    void Check(string what, bool ok)
    {
        Log((ok ? "PASS " : "FAIL ") + what);
        if (!ok)
        {
            failures++;
        }
    }

    string testDisk = Path.Combine(testDir, "boot-test.vdi");
    Quiet("VBoxManage", "closemedium", "disk", testDisk, "--delete");
    Quiet("VBoxManage", "closemedium", "disk", vdi);
    File.Delete(testDisk);
    Run("VBoxManage", "clonemedium", "disk", vdi, testDisk, "--format", "VDI");
    Quiet("VBoxManage", "closemedium", "disk", vdi);
    Run("VBoxManage", "createvm", "--name", name, "--ostype", "Debian_64", "--register", "--basefolder", baseFolder);
    try
    {
        Run("VBoxManage", "modifyvm", name, "--memory", "4096", "--cpus", "2", "--firmware", "efi", "--graphicscontroller", "vmsvga", "--vram", "128",
            "--nic1", "nat", "--usbohci", "on", "--mouse", "usbtablet", "--audio-driver", "none", "--uart1", "0x3F8", "4", "--uartmode1", "file", serial);
        Run("VBoxManage", "storagectl", name, "--name", "SATA", "--add", "sata", "--controller", "IntelAhci");
        Run("VBoxManage", "storageattach", name, "--storagectl", "SATA", "--port", "0", "--device", "0", "--type", "hdd", "--medium", testDisk);
        Run("VBoxManage", "startvm", name, "--type", "headless");

        string shot = Path.Combine(testDir, "boot.png");
        bool firstRun = false;
        DateTime deadline = DateTime.UtcNow.AddSeconds(int.Parse(Environment.GetEnvironmentVariable("BOOT_TIMEOUT") ?? "300"));
        while (DateTime.UtcNow < deadline && !firstRun)
        {
            await Task.Delay(5000);
            Quiet("VBoxManage", "controlvm", name, "screenshotpng", shot);
            if (File.Exists(shot))
            {
                Png image = Png.Load(shot);
                firstRun = image.Count("007ACC") > 100 && image.Count("252526") > 3000;
            }
        }

        Check("the shell's first-run page appears after boot", firstRun);
        if (firstRun)
        {
            Quiet("VBoxManage", "controlvm", name, "keyboardputscancode", "3c", "bc");
            await Task.Delay(6000);
            Quiet("VBoxManage", "controlvm", name, "screenshotpng", Path.Combine(testDir, "terminal.png"));
            Png terminal = Png.Load(Path.Combine(testDir, "terminal.png"));
            Check("the terminal opens (F2) without the first-run card", terminal.Count("1E1E1E") > 200000 && terminal.Count("007ACC") < 50);

            Quiet("VBoxManage", "controlvm", name, "keyboardputscancode", "e0", "5b", "e0", "db");
            await Task.Delay(5000);
            Quiet("VBoxManage", "controlvm", name, "screenshotpng", Path.Combine(testDir, "overview.png"));
            Png overview = Png.Load(Path.Combine(testDir, "overview.png"));
            Check("Super does nothing while the first run is showing (no overview button appears)", overview.Count("1E1E1E") > 200000 && overview.Count("007ACC") < 50);
            Quiet("VBoxManage", "controlvm", name, "keyboardputscancode", "e0", "5b", "e0", "db");
            await Task.Delay(3000);
            Quiet("VBoxManage", "controlvm", name, "screenshotpng", Path.Combine(testDir, "control.png"));

            // Super+Escape: the rescue window, whose terminal has a background of its own.
            Quiet("VBoxManage", "controlvm", name, "keyboardputscancode", "e0", "5b", "01", "81", "e0", "db");
            await Task.Delay(12000);
            Quiet("VBoxManage", "controlvm", name, "screenshotpng", Path.Combine(testDir, "rescue.png"));
            Check("Super+Escape opens the rescue window", Png.Load(Path.Combine(testDir, "rescue.png")).Count("101418") > 100000);

            // Ctrl+Alt+F3: the text console, which needs neither the compositor nor the shell.
            Quiet("VBoxManage", "controlvm", name, "keyboardputscancode", "1d", "38", "3d", "bd", "b8", "9d");
            await Task.Delay(5000);
            Quiet("VBoxManage", "controlvm", name, "screenshotpng", Path.Combine(testDir, "console.png"));
            Quiet("VBoxManage", "controlvm", name, "keyboardputscancode", "1c", "9c");
            await Task.Delay(12000);
            Quiet("VBoxManage", "controlvm", name, "screenshotpng", Path.Combine(testDir, "console-open.png"));
            Png waiting = Png.Load(Path.Combine(testDir, "console.png"));
            Png rescue = Png.Load(Path.Combine(testDir, "console-open.png"));
            Check("Ctrl+Alt+F3 shows the rescue app, which opens on Enter", waiting.Count("000000") > 200000 && rescue.Count("AAAAAA") > waiting.Count("AAAAAA") + 200);
        }
    }
    finally
    {
        Quiet("VBoxManage", "controlvm", name, "poweroff");
        Thread.Sleep(2000);
        Quiet("VBoxManage", "storageattach", name, "--storagectl", "SATA", "--port", "0", "--device", "0", "--medium", "none");
        Quiet("VBoxManage", "closemedium", "disk", testDisk, "--delete");
        if (!keepVm)
        {
            Quiet("VBoxManage", "unregistervm", name, "--delete");
        }
    }

    Log(failures == 0 ? "The image boots into the shell." : $"{failures} check(s) failed; see {testDir}.");
    return failures == 0 ? 0 : 1;
}

void Log(string message)
    => Console.WriteLine(message);

void Fail(string message)
    => throw new StopException(1, message);

void Run(string file, params string[] arguments)
{
    ProcessStartInfo info = new(file) { UseShellExecute = false };
    foreach (string argument in arguments)
    {
        info.ArgumentList.Add(argument);
    }

    using Process process = Process.Start(info)!;
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        Fail($"{file} {string.Join(' ', arguments.Take(3))} failed with exit code {process.ExitCode}.");
    }
}

void Quiet(string file, params string[] arguments)
{
    ProcessStartInfo info = new(file) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (string argument in arguments)
    {
        info.ArgumentList.Add(argument);
    }

    using Process process = Process.Start(info)!;
    process.StandardOutput.ReadToEnd();
    process.StandardError.ReadToEnd();
    process.WaitForExit();
}

string Capture(string file, params string[] arguments)
{
    ProcessStartInfo info = new(file) { UseShellExecute = false, RedirectStandardOutput = true };
    foreach (string argument in arguments)
    {
        info.ArgumentList.Add(argument);
    }

    using Process process = Process.Start(info)!;
    string output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        Fail($"{file} failed with exit code {process.ExitCode}.");
    }

    return output;
}

void WriteAsRoot(string path, string content)
{
    ProcessStartInfo info = new("sudo") { UseShellExecute = false, RedirectStandardInput = true };
    foreach (string argument in new[] { "-n", "tee", path })
    {
        info.ArgumentList.Add(argument);
    }

    info.RedirectStandardOutput = true;
    using Process process = Process.Start(info)!;
    process.StandardInput.Write(content);
    process.StandardInput.Close();
    process.StandardOutput.ReadToEnd();
    process.WaitForExit();
}

sealed class StopException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

sealed class Png
{
    private readonly byte[][] rows;
    private readonly int bpp;

    private Png(int width, int height, int bpp, byte[][] rows)
    {
        Width = width;
        Height = height;
        this.bpp = bpp;
        this.rows = rows;
    }

    public int Width { get; }

    public int Height { get; }

    public int Count(string colour)
    {
        int count = 0;
        for (int y = 0; y < Height; y += 2)
        {
            for (int x = 0; x < Width; x += 2)
            {
                int i = x * bpp;
                if ($"{rows[y][i]:X2}{rows[y][i + 1]:X2}{rows[y][i + 2]:X2}" == colour)
                {
                    count++;
                }
            }
        }

        return count;
    }

    public static Png Load(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        int width = 0;
        int height = 0;
        int colorType = 2;
        using MemoryStream compressed = new();
        int position = 8;
        while (position < data.Length)
        {
            int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position));
            string type = Encoding.ASCII.GetString(data, position + 4, 4);
            if (type == "IHDR")
            {
                width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position + 8));
                height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position + 12));
                colorType = data[position + 17];
            }
            else if (type == "IDAT")
            {
                compressed.Write(data, position + 8, length);
            }

            position += 12 + length;
        }

        compressed.Position = 0;
        using ZLibStream zlib = new(compressed, CompressionMode.Decompress);
        using MemoryStream decoded = new();
        zlib.CopyTo(decoded);
        byte[] bytes = decoded.ToArray();
        int bytesPerPixel = colorType == 6 ? 4 : 3;
        byte[][] rows = new byte[height][];
        byte[] previous = new byte[width * bytesPerPixel];
        int offset = 0;
        for (int y = 0; y < height; y++)
        {
            byte filter = bytes[offset++];
            byte[] line = new byte[width * bytesPerPixel];
            Array.Copy(bytes, offset, line, 0, line.Length);
            offset += line.Length;
            for (int x = 0; x < line.Length; x++)
            {
                int a = x >= bytesPerPixel ? line[x - bytesPerPixel] : 0;
                int b = previous[x];
                int c = x >= bytesPerPixel ? previous[x - bytesPerPixel] : 0;
                int p = a + b - c;
                int pa = Math.Abs(p - a);
                int pb = Math.Abs(p - b);
                int pc = Math.Abs(p - c);
                line[x] = (byte)(line[x] + filter switch { 1 => a, 2 => b, 3 => (a + b) >> 1, 4 => pa <= pb && pa <= pc ? a : pb <= pc ? b : c, _ => 0 });
            }

            rows[y] = line;
            previous = line;
        }

        return new Png(width, height, bytesPerPixel, rows);
    }
}
