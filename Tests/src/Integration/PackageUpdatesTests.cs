namespace Markwardt.AutoSystem.Tests;

public sealed class PackageUpdatesTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "updates-" + Guid.NewGuid().ToString("N"));

    public PackageUpdatesTests()
    {
        Directory.CreateDirectory(Fake("bin"));
        Directory.CreateDirectory(Path.Combine(root, "var", "lib", "auto-system", "graphics-guard"));
        File.WriteAllText(Path.Combine(root, "var", "lib", "auto-system", "setup-state.json"), "{\n  \"complete\": true\n}");
        File.WriteAllText(Fake("pending"), "");
        File.WriteAllText(Fake("autoremove"), "");
        Command("apt-get", """
            echo "apt-get ${*:7}" >> "$FAKE/calls"
            pins="$AUTOSYS_UPDATE_ROOT/etc/apt/preferences.d/auto-system-undone"
            case "${*:7}" in
              "-s upgrade"*)
                while read -r name version; do
                  grep -A1 -x "Package: $name" "$pins" 2>/dev/null | grep -qx "Pin: version $version" || echo "Inst $name [0] ($version Debian:13 [amd64])"
                done < "$FAKE/pending"
                ;;
              "-s autoremove") cat "$FAKE/autoremove" ;;
              *--download-only*) [ ! -f "$FAKE/offline" ] ;;
              "-y upgrade"*) [ ! -f "$FAKE/broken" ] || exit 100; : > "$FAKE/pending" ;;
            esac
            """);
        Command("dpkg", "echo \"dpkg $*\" >> \"$FAKE/calls\"");
        Command("findmnt", "cat \"$FAKE/subvolume\" 2>/dev/null || echo /@");
        Command("busctl", "cat \"$FAKE/metered\" 2>/dev/null || echo 'u 4'");
        Command("snapshot", "echo \"snapshot $*\" >> \"$FAKE/calls\"");
    }

    private static string Script => Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "libexec", "auto-system", "update-packages");

    private string Pins => Path.Combine(root, "etc", "apt", "preferences.d", "auto-system-undone");

    public void Dispose()
        => Directory.Delete(root, recursive: true);

    [Fact]
    public async Task PendingUpdatesAreInstalledAfterTheSystemWasSaved()
    {
        File.WriteAllText(Fake("pending"), "openssl 3.5.1-1+deb13u1\n");
        File.WriteAllText(Fake("autoremove"), "Remv linux-image-6.12.1-amd64 [6.12.1]\nRemv libold [1.0]\n");

        Assert.Equal(0, await Run());

        List<string> calls = Calls();
        int saved = calls.IndexOf("snapshot take Before updating packages");
        int installed = calls.IndexOf("apt-get -y upgrade --with-new-pkgs");
        Assert.True(saved > calls.IndexOf("apt-get -y --download-only upgrade --with-new-pkgs"));
        Assert.True(installed > saved);
        Assert.Contains("apt-get -y purge linux-image-6.12.1-amd64", calls);
        Assert.Contains("apt-get clean", calls);
    }

    [Fact]
    public async Task NothingIsSavedOrInstalledWithoutPendingUpdates()
    {
        Assert.Equal(0, await Run());

        Assert.DoesNotContain(Calls(), call => call.StartsWith("snapshot", StringComparison.Ordinal) || call.StartsWith("apt-get -y", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("var/lib/auto-system/graphics-guard/pending", "1")]
    [InlineData("var/lib/auto-system/setup-state.json", "{\n  \"complete\": false\n}")]
    [InlineData("fake/metered", "u 1")]
    [InlineData("fake/subvolume", "/@replaced-1")]
    public async Task UpdatesWaitWhileTheMachineIsNotReadyForThem(string file, string content)
    {
        File.WriteAllText(Fake("pending"), "openssl 2\n");
        File.WriteAllText(Path.Combine(root, file), content);

        Assert.Equal(0, await Run());

        Assert.Empty(Calls());
    }

    [Fact]
    public async Task AnUpdateThatWasUndoneIsNotInstalledAgainButANewerOneIs()
    {
        File.WriteAllText(Fake("pending"), "openssl 2\n");
        await Run();
        File.Delete(Fake("calls"));

        File.WriteAllText(Fake("pending"), "openssl 2\n");
        Assert.Equal(0, await Run());

        Assert.Contains("Package: openssl\nPin: version 2\nPin-Priority: -1", File.ReadAllText(Pins), StringComparison.Ordinal);
        Assert.DoesNotContain("apt-get -y upgrade --with-new-pkgs", Calls());

        File.WriteAllText(Fake("pending"), "openssl 3\n");
        Assert.Equal(0, await Run());

        Assert.False(File.Exists(Pins));
        Assert.Contains("apt-get -y upgrade --with-new-pkgs", Calls());
    }

    [Fact]
    public async Task AnUpdateThatKeepsFailingSavesTheSystemOnce()
    {
        File.WriteAllText(Fake("pending"), "openssl 2\n");
        File.WriteAllText(Fake("broken"), "");

        Assert.Equal(1, await Run());
        Assert.Equal(1, await Run());

        Assert.Single(Calls(), "snapshot take Before updating packages");
        Assert.False(File.Exists(Pins));
    }

    [Fact]
    public async Task NothingIsSavedWhenTheUpdatesCannotBeDownloaded()
    {
        File.WriteAllText(Fake("pending"), "openssl 2\n");
        File.WriteAllText(Fake("offline"), "");

        Assert.Equal(1, await Run());

        Assert.DoesNotContain(Calls(), call => call.StartsWith("snapshot", StringComparison.Ordinal));
    }

    private string Fake(string name)
        => Path.Combine(root, "fake", name);

    private List<string> Calls()
        => File.Exists(Fake("calls")) ? [.. File.ReadAllLines(Fake("calls"))] : [];

    private void Command(string name, string body)
    {
        string path = Fake(Path.Combine("bin", name));
        File.WriteAllText(path, "#!/bin/bash\n" + body + "\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private async Task<int> Run()
    {
        System.Diagnostics.ProcessStartInfo info = new("bash") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        info.ArgumentList.Add(Script);
        info.Environment["PATH"] = Fake("bin") + ":" + Environment.GetEnvironmentVariable("PATH");
        info.Environment["FAKE"] = Path.Combine(root, "fake");
        info.Environment["AUTOSYS_UPDATE_ROOT"] = root;
        info.Environment["AUTOSYS_SNAPSHOT"] = Fake(Path.Combine("bin", "snapshot"));
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        await Task.WhenAll(process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}
