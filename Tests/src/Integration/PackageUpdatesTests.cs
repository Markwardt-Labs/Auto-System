namespace Markwardt.AutoSystem.Tests;

public sealed class PackageUpdatesTests : IDisposable
{
    private readonly FakeMachine machine = new();

    private string Pins => Path.Combine(machine.Root, "etc", "apt", "preferences.d", "auto-system-undone");

    public void Dispose()
        => machine.Dispose();

    [Fact]
    public async Task PendingUpdatesAreInstalledAfterTheSystemWasSaved()
    {
        File.WriteAllText(machine.Fake("pending"), "openssl 3.5.1-1+deb13u1\n");
        File.WriteAllText(machine.Fake("autoremove"), "Remv linux-image-6.12.1-amd64 [6.12.1]\nRemv libold [1.0]\n");

        Assert.Equal(0, await Update());

        List<string> calls = machine.Calls();
        int saved = calls.IndexOf("snapshot take Before updating packages");
        int installed = calls.IndexOf("apt-get -y upgrade --with-new-pkgs");
        Assert.True(saved > calls.IndexOf("apt-get -y --download-only upgrade --with-new-pkgs"));
        Assert.True(installed > saved);
        Assert.Contains("apt-get -y purge linux-image-6.12.1-amd64", calls);
        Assert.Contains("apt-get clean", calls);
        Assert.Contains("flatpak update --noninteractive -y", calls);
    }

    [Fact]
    public async Task NothingIsSavedOrInstalledWithoutPendingUpdates()
    {
        Assert.Equal(0, await Update());

        Assert.DoesNotContain(machine.Calls(), call => call.StartsWith("snapshot", StringComparison.Ordinal) || call.StartsWith("apt-get -y", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("var/lib/auto-system/graphics-guard/pending", "1")]
    [InlineData("var/lib/auto-system/setup-state.json", "{\n  \"complete\": false\n}")]
    [InlineData("fake/metered", "u 1")]
    [InlineData("fake/subvolume", "/@replaced-1")]
    public async Task UpdatesWaitWhileTheMachineIsNotReadyForThem(string file, string content)
    {
        File.WriteAllText(machine.Fake("pending"), "openssl 2\n");
        File.WriteAllText(Path.Combine(machine.Root, file), content);
        await machine.Release("0.1.200");

        Assert.Equal(0, await Update());

        Assert.Empty(machine.Calls());
        Assert.False(File.Exists(machine.Fake("fetched")));
    }

    [Fact]
    public async Task AnUpdateThatWasUndoneIsNotInstalledAgainButANewerOneIs()
    {
        File.WriteAllText(machine.Fake("pending"), "openssl 2\n");
        await Update();
        File.Delete(machine.Fake("calls"));

        File.WriteAllText(machine.Fake("pending"), "openssl 2\n");
        Assert.Equal(0, await Update());

        Assert.Contains("Package: openssl\nPin: version 2\nPin-Priority: -1", File.ReadAllText(Pins), StringComparison.Ordinal);
        Assert.DoesNotContain("apt-get -y upgrade --with-new-pkgs", machine.Calls());

        File.WriteAllText(machine.Fake("pending"), "openssl 3\n");
        Assert.Equal(0, await Update());

        Assert.False(File.Exists(Pins));
        Assert.Contains("apt-get -y upgrade --with-new-pkgs", machine.Calls());
    }

    [Fact]
    public async Task AnUpdateThatKeepsFailingSavesTheSystemOnce()
    {
        File.WriteAllText(machine.Fake("pending"), "openssl 2\n");
        File.WriteAllText(machine.Fake("broken"), "");

        Assert.Equal(1, await Update());
        Assert.Equal(1, await Update());

        Assert.Single(machine.Calls(), "snapshot take Before updating packages");
        Assert.False(File.Exists(Pins));
    }

    [Fact]
    public async Task NothingIsSavedWhenTheUpdatesCannotBeDownloaded()
    {
        File.WriteAllText(machine.Fake("pending"), "openssl 2\n");
        File.WriteAllText(machine.Fake("offline"), "");

        Assert.Equal(1, await Update());

        Assert.DoesNotContain(machine.Calls(), call => call.StartsWith("snapshot", StringComparison.Ordinal));
    }

    private Task<int> Update()
        => machine.Run("usr/libexec/auto-system/update-packages");
}
