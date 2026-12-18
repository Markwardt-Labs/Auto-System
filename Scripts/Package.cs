// Builds the Auto System Debian package (.build/package/auto-system_<version>_amd64.deb): the compositor, the ctrl
// runtime, the shipped shell scripts, the services and the files under Image/rootfs. The image is built by installing
// it (Scripts/Image.cs), and an installed machine is updated with it (auto-system-update). Build the compositor first
// with Scripts/Compositor.cs. Options: --skip-artifacts (do not republish the programs). AUTOSYS_VERSION sets the
// version, which decides what an installed machine takes for newer (a release sets its tag). A local build is numbered
// between releases: the newest x.x.x tag it contains, or 0.0.0, then + and the time of the build.
// File-based app (dotnet run) - run from the repo root, e.g. `dotnet run Scripts/Package.cs`.

using System.Diagnostics;
using System.Globalization;

string repo = Directory.GetCurrentDirectory();
string output = Path.Combine(repo, ".build", "package");
string stage = Path.Combine(output, "stage");
string version = Environment.GetEnvironmentVariable("AUTOSYS_VERSION") is { Length: > 0 } given ? given : $"{LatestRelease()}+{DateTime.UtcNow.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)}";

string[] depends =
[
    "systemd", "systemd-sysv", "dbus", "dbus-user-session", "libpam-systemd", "sudo", "login", "passwd", "adduser", "util-linux", "mount", "procps", "kmod",
    "initramfs-tools", "grub-common", "grub2-common", "grub-efi-amd64-bin", "e2fsprogs", "dosfstools", "btrfs-progs", "cloud-guest-utils", "gdisk", "rsync", "diffutils", "parted",
    "network-manager", "polkitd", "wpasupplicant", "curl", "unzip", "tmux", "nano", "pciutils", "usbutils", "systemd-timesyncd", "brightnessctl", "power-profiles-daemon", "xdg-utils", "plymouth", "kbd", "foot", "iproute2",
    "xwayland", "libwlroots-0.18", "libseat1", "libinput10", "libxkbcommon0", "xkb-data", "libgbm1", "libegl1", "libgles2", "libgl1-mesa-dri", "libvulkan1", "mesa-vulkan-drivers", "libdrm2",
    "libcairo2", "libpango-1.0-0", "libpangocairo-1.0-0", "libjson-c5", "libpixman-1-0", "libwayland-server0", "libwayland-client0", "libwayland-cursor0", "libwayland-egl1", "libglib2.0-0t64",
    "fonts-dejavu-core", "adwaita-icon-theme", "libfontconfig1", "libfreetype6", "libicu76", "libssl3t64", "libstdc++6", "libgomp1", "zlib1g",
    "pipewire-bin", "at-spi2-core", "cups", "cups-client", "cups-filters", "cups-browsed", "ipp-usb", "tesseract-ocr", "tesseract-ocr-eng", "qrencode", "zbar-tools", "espeak-ng",
];

if (!File.Exists(Path.Combine(repo, ".build", "cbuild", "auto-system-compositor")))
{
    Console.Error.WriteLine("The compositor is not built. Run `dotnet run Scripts/Compositor.cs` first.");
    return 1;
}

if (!args.Contains("--skip-artifacts"))
{
    // Publishing for a runtime identifier adds it to the lock files, which the repository keeps without it.
    Dictionary<string, byte[]> locks = new[] { "Core", "Ctrl", "Rescue", "Service", "Voice", "Remote" }
        .Select(project => Path.Combine(repo, project, "packages.lock.json"))
        .Where(File.Exists)
        .ToDictionary(path => path, File.ReadAllBytes);
    bool published = true;
    try
    {
        foreach ((string project, string folder) in new[] { ("Ctrl", "ctrl"), ("Rescue", "rescue"), ("Service", "service"), ("Voice", "voice"), ("Remote", "remote") })
        {
            published = published && Succeeds("dotnet", "publish", $"{project}/{project}.csproj", "-c", "Release", "-r", "linux-x64", "-o", $".build/{folder}-publish");
        }
    }
    finally
    {
        foreach ((string path, byte[] content) in locks)
        {
            File.WriteAllBytes(path, content);
        }
    }

    if (!published)
    {
        return 1;
    }
}

if (Directory.Exists(stage))
{
    Directory.Delete(stage, true);
}

Directory.CreateDirectory(stage);
Run("cp", "-a", Path.Combine(repo, "Image", "rootfs") + "/.", stage);
Install(".build/cbuild/auto-system-compositor", "usr/bin/auto-system-compositor", "755");
Install(".build/cbuild/auto-system-notifyd", "usr/bin/auto-system-notifyd", "755");
Install(".build/ctrl-publish/ctrl", "usr/bin/ctrl", "755");
Install(".build/rescue-publish/auto-rescue", "usr/bin/auto-rescue", "755");
Install(".build/service-publish/auto-agent", "usr/bin/auto-agent", "755");
Install(".build/remote-publish/auto-remote", "usr/bin/auto-remote", "755");
// The speech recognizer keeps its native libraries beside it.
string voice = Path.Combine(stage, "usr", "lib", "auto-system", "voice");
Directory.CreateDirectory(voice);
Run("cp", "-a", Path.Combine(repo, ".build", "voice-publish") + "/.", voice);
File.CreateSymbolicLink(Path.Combine(stage, "usr", "bin", "auto-voice"), "../lib/auto-system/voice/auto-voice");

// The shipped scripts stay with root; the live copy is made from them when the package is configured.
string factory = Path.Combine(stage, "usr", "share", "auto-system", "factory");
Directory.CreateDirectory(factory);
Run("cp", "-a", Path.Combine(repo, "System") + "/.", factory);
foreach (string script in Directory.GetFiles(Path.Combine(repo, "System", "Commands"), "*.ctrl"))
{
    File.SetUnixFileMode(Path.Combine(factory, "Commands", Path.GetFileName(script)), (UnixFileMode)0b111_101_101);
    File.CreateSymbolicLink(Path.Combine(stage, "usr", "bin", "auto-" + Path.GetFileNameWithoutExtension(script).ToLowerInvariant()), $"/usr/share/auto-system/System/Commands/{Path.GetFileName(script)}");
}

Install("THIRD-PARTY-NOTICES.txt", "usr/share/doc/auto-system/THIRD-PARTY-NOTICES.txt", "644");
Install("LICENSE", "usr/share/doc/auto-system/LICENSE", "644");
Run("chmod", "-R", "go-w", stage);
foreach (string folder in new[] { "usr/libexec/auto-system", "etc/grub.d", "usr/local/sbin", "usr/sbin", "etc/initramfs-tools/scripts" })
{
    Run("chmod", "-R", "a+rx", Path.Combine(stage, folder));
}

File.SetUnixFileMode(Path.Combine(stage, "etc", "sudoers.d", "auto-system"), UnixFileMode.UserRead | UnixFileMode.GroupRead);

string control = Path.Combine(stage, "DEBIAN");
Directory.CreateDirectory(control);
File.WriteAllText(Path.Combine(control, "control"), $"""
    Package: auto-system
    Version: {version}
    Architecture: amd64
    Maintainer: Markwardt Labs <noreply@github.com>
    Section: x11
    Priority: optional
    Depends: {string.Join(", ", depends)}
    Description: Auto System, a desktop that an AI agent runs and the user guides
     The compositor, the Control Script runtime and shell, and the agent, rescue, speech and phone services.

    """);
// dpkg takes only regular files as configuration files.
File.WriteAllLines(Path.Combine(control, "conffiles"), Directory.EnumerateFiles(Path.Combine(stage, "etc"), "*", SearchOption.AllDirectories)
    .Where(file => new FileInfo(file).LinkTarget is null)
    .Select(file => "/" + Path.GetRelativePath(stage, file)).Order(StringComparer.Ordinal));
foreach (string script in new[] { "preinst", "postinst" })
{
    File.Copy(Path.Combine(repo, "Scripts", "Package", script), Path.Combine(control, script));
    File.SetUnixFileMode(Path.Combine(control, script), (UnixFileMode)0b111_101_101);
}

foreach (string old in Directory.GetFiles(output, "*.deb"))
{
    File.Delete(old);
}

string package = Path.Combine(output, $"auto-system_{version}_amd64.deb");
Run("dpkg-deb", "--root-owner-group", "-Zxz", "-z3", "--build", stage, package);
Directory.Delete(stage, true);
Console.WriteLine($"Package ready: {package}");
return 0;

string LatestRelease()
{
    ProcessStartInfo info = new("git") { UseShellExecute = false, RedirectStandardOutput = true, WorkingDirectory = repo };
    info.ArgumentList.Add("tag");
    info.ArgumentList.Add("--merged");
    using Process process = Process.Start(info)!;
    string tags = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return tags.Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Where(tag => tag.Split('.') is { Length: 3 } parts && parts.All(part => part.Length > 0 && part.All(char.IsAsciiDigit)))
        .Select(Version.Parse)
        .Max()?.ToString() ?? "0.0.0";
}

void Install(string source, string target, string mode)
    => Run("install", "-D", "-m", mode, Path.Combine(repo, source), Path.Combine(stage, target));

void Run(string file, params string[] arguments)
{
    if (!Succeeds(file, arguments))
    {
        Environment.Exit(1);
    }
}

bool Succeeds(string file, params string[] arguments)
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
        Console.Error.WriteLine($"{file} {string.Join(' ', arguments.Take(3))} failed with exit code {process.ExitCode}.");
    }

    return process.ExitCode == 0;
}
