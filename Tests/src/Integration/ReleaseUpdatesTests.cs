namespace Markwardt.AutoSystem.Tests;

public sealed class ReleaseUpdatesTests : IDisposable
{
    private readonly FakeMachine machine = new();

    public void Dispose()
        => machine.Dispose();

    [Fact]
    public async Task ANewerReleaseIsFetchedAndLeftForTheNextStart()
    {
        await machine.Release("0.1.200");

        Assert.Equal(0, await Fetch());

        Assert.Equal("0.1.200", File.ReadAllText(machine.State("release/version")).Trim());
        Assert.True(File.Exists(machine.State("release/auto-system.deb")));
        Assert.False(File.Exists(machine.State("release/manual")));
        Assert.DoesNotContain(machine.Calls(), call => call.StartsWith("apt-get install", StringComparison.Ordinal) && !call.Contains("--download-only", StringComparison.Ordinal));

        File.Delete(machine.Fake("fetched"));
        Assert.Equal(0, await Fetch());
        Assert.Equal(["curl SHA256SUMS"], File.ReadAllLines(machine.Fake("fetched")));
    }

    [Theory]
    [InlineData("0.1.100", null)]
    [InlineData("0.1.90", null)]
    [InlineData("0.1.200", "0.1.200")]
    public async Task AReleaseThatIsNotNewerOrWasDealtWithIsLeftAlone(string released, string? tried)
    {
        await machine.Release(released);
        Directory.CreateDirectory(machine.State(""));
        if (tried is not null)
        {
            File.WriteAllText(machine.State("release-tried"), tried);
        }

        Assert.Equal(0, await Fetch());

        Assert.False(Directory.Exists(machine.State("release")));
    }

    [Fact]
    public async Task ADownloadThatDoesNotMatchItsChecksumIsDropped()
    {
        await machine.Release("0.1.200", new string('0', 64));

        Assert.Equal(1, await Fetch());

        Assert.False(Directory.Exists(machine.State("release")));
        Assert.False(File.Exists(machine.State("fetched.deb")));
    }

    [Fact]
    public async Task APackageChosenByHandIsNotReplacedByARelease()
    {
        string package = await machine.Package(machine.Fake("mine.deb"), "auto-system", "0.1.50");
        Assert.Equal(0, await machine.Run("usr/sbin/auto-system-update", package));
        await machine.Release("0.1.200");

        Assert.Equal(0, await Fetch());

        Assert.Equal("0.1.50", File.ReadAllText(machine.State("release/version")).Trim());
    }

    [Fact]
    public async Task AnotherPackageIsRefused()
    {
        string package = await machine.Package(machine.Fake("other.deb"), "other", "1");

        Assert.Equal(1, await machine.Run("usr/sbin/auto-system-update", package));

        Assert.False(Directory.Exists(machine.State("release")));
    }

    [Fact]
    public async Task TheWaitingPackageIsInstalledAtStartAndNotFetchedAgainAfterAnUndo()
    {
        await machine.Release("0.1.200");
        await Fetch();

        Assert.Equal(0, await Apply());

        List<string> calls = machine.Calls();
        int saved = calls.IndexOf("snapshot take Before updating Auto System");
        Assert.True(saved >= 0);
        Assert.Contains(calls.Skip(saved), call => call.StartsWith("apt-get install", StringComparison.Ordinal));
        Assert.False(Directory.Exists(machine.State("release")));

        // The installed version is the old one again, as after a restored snapshot.
        Assert.Equal(0, await Fetch());
        Assert.False(Directory.Exists(machine.State("release")));
    }

    [Fact]
    public async Task AnInstallThatFailsIsTriedOnceMoreAndThenGivenUp()
    {
        await machine.Release("0.1.200");
        await Fetch();
        File.WriteAllText(machine.Fake("broken"), "");

        Assert.Equal(1, await Apply());
        Assert.True(Directory.Exists(machine.State("release")));
        Assert.Equal(1, await Apply());
        Assert.Equal(1, await Apply());

        Assert.False(Directory.Exists(machine.State("release")));
        Assert.Single(machine.Calls(), "snapshot take Before updating Auto System");
        Assert.Equal("0.1.200", File.ReadAllText(machine.State("release-tried")).Trim());
    }

    [Fact]
    public async Task NothingIsInstalledWhileTheGraphicsGuardIsArmed()
    {
        await machine.Release("0.1.200");
        await Fetch();
        File.WriteAllText(Path.Combine(machine.Root, "var", "lib", "auto-system", "graphics-guard", "pending"), "1");

        Assert.Equal(0, await Apply());

        Assert.True(Directory.Exists(machine.State("release")));
        Assert.DoesNotContain("snapshot take Before updating Auto System", machine.Calls());
    }

    private Task<int> Fetch()
        => machine.Run("usr/libexec/auto-system/update-packages");

    private Task<int> Apply()
        => machine.Run("usr/libexec/auto-system/apply-release");
}
