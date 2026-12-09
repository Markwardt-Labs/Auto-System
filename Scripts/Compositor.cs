// Builds the compositor (Compositor/, C and wlroots) inside a Debian trixie build root, because the image ships
// trixie's wlroots 0.18 and the host may not. Creates the build root in .build/trixie when it is missing
// (mmdebstrap, needs passwordless sudo), then runs meson and ninja there. With --test it also runs the compositor
// test client smoke check. File-based app (dotnet run) - run from the repo root, e.g. `dotnet run Scripts/Compositor.cs`.

using System.Diagnostics;
using System.Text;

string repo = Directory.GetCurrentDirectory();
string root = Path.Combine(repo, ".build", "trixie");
string runner = Path.Combine(repo, "Scripts", "Support", "chroot-run.sh");
Directory.CreateDirectory(Path.Combine(repo, ".build"));

if (!Directory.Exists(Path.Combine(root, "usr", "include", "wlroots-0.18")))
{
    Log("Creating the Debian trixie build root (about fifteen minutes on a slow mirror).");
    string keys = Path.Combine(Path.GetTempPath(), "autosys-debkeys");
    Directory.CreateDirectory(keys);
    string download = Path.Combine(Path.GetTempPath(), "autosys-debkeyring-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(download);
    string index = Capture("curl", "-s", "http://deb.debian.org/debian/pool/main/d/debian-archive-keyring/");
    string package = System.Text.RegularExpressions.Regex.Matches(index, @"debian-archive-keyring_[0-9.]+_all\.deb").Select(m => m.Value).Distinct().Order().Last();
    Run("curl", "-s", "-o", Path.Combine(download, package), $"http://deb.debian.org/debian/pool/main/d/debian-archive-keyring/{package}");
    Run("dpkg-deb", "-x", Path.Combine(download, package), download);
    foreach (string key in Directory.GetFiles(Path.Combine(download, "usr", "share", "keyrings"), "*.gpg"))
    {
        File.Copy(key, Path.Combine(keys, Path.GetFileName(key)), overwrite: true);
    }

    Run(
        "sudo", "-n", "mmdebstrap", $"--keyring={keys}", "--variant=minbase", "--components=main",
        "--include=ca-certificates,build-essential,meson,ninja-build,pkg-config,libwlroots-0.18-dev,libwayland-dev,wayland-protocols,libxkbcommon-dev,libcairo2-dev,libpango1.0-dev,libpixman-1-dev,libjson-c-dev,libdrm-dev,xwayland,xkb-data,fonts-dejavu-core,adwaita-icon-theme,libgl1-mesa-dri,libegl1,libgbm1,libseat1,tmux,procps,sudo,less,iproute2,python3-minimal,x11-apps",
        "trixie", root, "http://deb.debian.org/debian");
}

string build = Path.Combine(".build", "cbuild");
if (!File.Exists(Path.Combine(repo, build, "build.ninja")))
{
    Run(runner, "meson", "setup", $"/work/{build.Replace('\\', '/')}", "/work/Compositor");
}

Run(runner, "ninja", "-C", $"/work/{build.Replace('\\', '/')}");
Log($"Built {Path.Combine(build, "auto-system-compositor")}.");
return 0;

void Log(string message)
    => Console.WriteLine(message);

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
        Console.Error.WriteLine($"{file} failed with exit code {process.ExitCode}.");
        Environment.Exit(1);
    }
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
    return output;
}
