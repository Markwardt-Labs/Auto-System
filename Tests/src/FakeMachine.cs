namespace Markwardt.AutoSystem.Tests;

/// <summary>A temporary root and stand-ins for the system commands, which the update scripts run against.</summary>
public sealed class FakeMachine : IDisposable
{
    /// <summary>Creates the root, set up and ready for updates.</summary>
    public FakeMachine()
    {
        Directory.CreateDirectory(Fake("bin"));
        Directory.CreateDirectory(Fake("site"));
        Directory.CreateDirectory(Path.Combine(Root, "var", "lib", "auto-system", "graphics-guard"));
        Directory.CreateDirectory(Path.Combine(Root, "etc", "auto-system"));
        File.WriteAllText(Path.Combine(Root, "var", "lib", "auto-system", "setup-state.json"), "{\n  \"complete\": true\n}");
        File.WriteAllText(Path.Combine(Root, "etc", "auto-system", "releases"), "https://releases.invalid/releases\n");
        File.WriteAllText(Fake("pending"), "");
        File.WriteAllText(Fake("autoremove"), "");
        File.WriteAllText(Fake("installed"), "0.1.100");
        Command("apt-get", """
            args=()
            while [ $# -gt 0 ]; do
              if [ "$1" = -o ]; then shift 2; continue; fi
              args+=("$1")
              shift
            done
            set -- "${args[@]}"
            echo "apt-get $*" >> "$FAKE/calls"
            pins="$AUTOSYS_UPDATE_ROOT/etc/apt/preferences.d/auto-system-undone"
            case "$*" in
              "-s upgrade"*)
                while read -r name version; do
                  grep -A1 -x "Package: $name" "$pins" 2>/dev/null | grep -qx "Pin: version $version" || echo "Inst $name [0] ($version Debian:13 [amd64])"
                done < "$FAKE/pending"
                ;;
              "-s autoremove") cat "$FAKE/autoremove" ;;
              *--download-only*) [ ! -f "$FAKE/offline" ] ;;
              "-y upgrade"*) [ ! -f "$FAKE/broken" ] || exit 100; : > "$FAKE/pending" ;;
              "install -y"*) [ ! -f "$FAKE/broken" ] || exit 100 ;;
            esac
            """);
        Command("dpkg", "if [ \"$1\" = --compare-versions ]; then exec /usr/bin/dpkg \"$@\"; fi; echo \"dpkg $*\" >> \"$FAKE/calls\"");
        Command("dpkg-query", "cat \"$FAKE/installed\"");
        Command("findmnt", "cat \"$FAKE/subvolume\" 2>/dev/null || echo /@");
        Command("busctl", "cat \"$FAKE/metered\" 2>/dev/null || echo 'u 4'");
        Command("flatpak", "echo \"flatpak $*\" >> \"$FAKE/calls\"");
        Command("snapshot", "echo \"snapshot $*\" >> \"$FAKE/calls\"");
        Command("curl", """
            out=
            while [ $# -gt 0 ]; do
              case "$1" in
                -o) out=$2; shift 2 ;;
                --proto | --max-time | --speed-limit | --speed-time) shift 2 ;;
                -*) shift ;;
                *) url=$1; shift ;;
              esac
            done
            echo "curl ${url##*/}" >> "$FAKE/fetched"
            file="$FAKE/site/${url##*/}"
            [ -f "$file" ] || exit 22
            if [ -n "$out" ]; then cp "$file" "$out"; else cat "$file"; fi
            """);
    }

    /// <summary>Gets the root the scripts work in.</summary>
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "updates-" + Guid.NewGuid().ToString("N"));

    /// <summary>Gets the path of a file the stand-ins read or write.</summary>
    /// <param name="name">The file.</param>
    /// <returns>The path.</returns>
    public string Fake(string name)
        => Path.Combine(Root, "fake", name);

    /// <summary>Gets a path under the folder of the background updates.</summary>
    /// <param name="name">The file.</param>
    /// <returns>The path.</returns>
    public string State(string name)
        => Path.Combine(Root, "var", "lib", "auto-system", "updates", name);

    /// <summary>Gets the calls of apt, dpkg and the snapshot script.</summary>
    /// <returns>One line for each call.</returns>
    public List<string> Calls()
        => File.Exists(Fake("calls")) ? [.. File.ReadAllLines(Fake("calls"))] : [];

    /// <summary>Publishes an Auto System package as the latest release.</summary>
    /// <param name="version">Its version.</param>
    /// <param name="checksum">The checksum to announce instead of the right one.</param>
    public async Task Release(string version, string? checksum = null)
    {
        string name = $"auto-system_{version}_amd64.deb";
        string package = await Package(Fake(Path.Combine("site", name)), "auto-system", version);
        checksum ??= Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(package)));
        await File.WriteAllTextAsync(Fake(Path.Combine("site", "SHA256SUMS")), $"{checksum}  {name}\n");
    }

    /// <summary>Builds an empty package.</summary>
    /// <param name="path">Where to write it.</param>
    /// <param name="name">Its name.</param>
    /// <param name="version">Its version.</param>
    /// <returns>The path.</returns>
    public async Task<string> Package(string path, string name, string version)
    {
        string folder = Fake(Path.Combine("build", $"{name}-{version}"));
        Directory.CreateDirectory(Path.Combine(folder, "DEBIAN"));
        await File.WriteAllTextAsync(Path.Combine(folder, "DEBIAN", "control"), $"Package: {name}\nVersion: {version}\nArchitecture: amd64\nMaintainer: t <t@example.invalid>\nDescription: test\n");
        Assert.Equal(0, await Execute("dpkg-deb", "--root-owner-group", "--build", folder, path));
        return path;
    }

    /// <summary>Runs one of the scripts of the image against this root.</summary>
    /// <param name="script">Its path in the image.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns>The exit code.</returns>
    public Task<int> Run(string script, params string[] arguments)
        => Execute("bash", [Script(script), .. arguments]);

    /// <inheritdoc />
    public void Dispose()
        => Directory.Delete(Root, recursive: true);

    private static string Script(string path)
        => Path.Combine([ChrootRoot.Repository, "Image", "rootfs", .. path.Split('/', StringSplitOptions.RemoveEmptyEntries)]);

    private void Command(string name, string body)
    {
        string path = Fake(Path.Combine("bin", name));
        File.WriteAllText(path, "#!/bin/bash\n" + body + "\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private async Task<int> Execute(string file, params string[] arguments)
    {
        System.Diagnostics.ProcessStartInfo info = new(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["PATH"] = Fake("bin") + ":" + Environment.GetEnvironmentVariable("PATH");
        info.Environment["FAKE"] = Path.Combine(Root, "fake");
        info.Environment["AUTOSYS_UPDATE_ROOT"] = Root;
        info.Environment["AUTOSYS_SNAPSHOT"] = Fake(Path.Combine("bin", "snapshot"));
        info.Environment["AUTOSYS_UPDATE_COMMAND"] = Script("usr/sbin/auto-system-update");
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        await Task.WhenAll(process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}
