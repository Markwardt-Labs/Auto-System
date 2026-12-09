#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

public sealed class RuntimeLocationsTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    private RuntimeLocations Locations(Dictionary<string, string> variables)
        => new(new SystemRuntimeFolders(variables.GetValueOrDefault), new PeerCredentials(), variables.GetValueOrDefault);

    public void Dispose()
        => folder.Dispose();

    [Theory]
    [InlineData("default", true)]
    [InlineData("agent", true)]
    [InlineData("a", true)]
    [InlineData("0", true)]
    [InlineData("a-b-c", true)]
    [InlineData("Agent", false)]
    [InlineData("-a", false)]
    [InlineData("a_b", false)]
    [InlineData("", false)]
    [InlineData("a/b", false)]
    [InlineData("..", false)]
    public void ValidatesRuntimeNames(string name, bool valid)
        => Assert.Equal(valid, Locations([]).IsValidName(name));

    [Fact]
    public void ThirtyTwoCharactersAreValidAndThirtyThreeAreNot()
    {
        RuntimeLocations locations = Locations([]);

        Assert.True(locations.IsValidName(new string('a', 32)));
        Assert.False(locations.IsValidName(new string('a', 33)));
    }

    [Fact]
    public void SocketIsUnderTheRuntimeDirectory()
    {
        string run = folder.Combine("run");
        Directory.CreateDirectory(run);

        string path = Locations(new() { ["XDG_RUNTIME_DIR"] = run }).SocketPath("agent");

        Assert.Equal(Path.Combine(run, "ctrl", "agent.sock"), path);
    }

    [Fact]
    public void LockSitsBesideTheSocket()
    {
        string run = folder.Combine("run");
        Directory.CreateDirectory(run);

        string path = Locations(new() { ["XDG_RUNTIME_DIR"] = run }).LockPath("agent");

        Assert.Equal(Path.Combine(run, "ctrl", "agent.lock"), path);
    }

    [Fact]
    public void RuntimeDirectoryIsCreatedPrivately()
    {
        string run = folder.Combine("run");
        Directory.CreateDirectory(run);

        Locations(new() { ["XDG_RUNTIME_DIR"] = run }).SocketPath("default");

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Path.Combine(run, "ctrl")));
    }

    [Fact]
    public void LooseDirectoryPermissionsAreRefused()
    {
        string run = folder.Combine("run");
        Directory.CreateDirectory(Path.Combine(run, "ctrl"));
        File.SetUnixFileMode(Path.Combine(run, "ctrl"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => Locations(new() { ["XDG_RUNTIME_DIR"] = run }).SocketPath("default"));

        Assert.Contains("not private", failure.Message);
    }

    [Fact]
    public void SymbolicLinkDirectoryIsRefused()
    {
        string run = folder.Combine("run");
        string real = folder.Combine("real");
        Directory.CreateDirectory(run);
        Directory.CreateDirectory(real);
        Directory.CreateSymbolicLink(Path.Combine(run, "ctrl"), real);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => Locations(new() { ["XDG_RUNTIME_DIR"] = run }).SocketPath("default"));

        Assert.Contains("symbolic link", failure.Message);
    }

    [Fact]
    public void InvalidNameThrows()
    {
        string run = folder.Combine("run");
        Directory.CreateDirectory(run);

        Assert.Throws<InvalidOperationException>(() => Locations(new() { ["XDG_RUNTIME_DIR"] = run }).SocketPath("Bad Name"));
    }

    [Fact]
    public void TooLongSocketPathThrows()
    {
        string run = folder.Combine(new string('d', 120));
        Directory.CreateDirectory(run);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => Locations(new() { ["XDG_RUNTIME_DIR"] = run }).SocketPath("default"));

        Assert.Contains("too long", failure.Message);
    }

    [Fact]
    public void FallsBackToTmpWithTheUserId()
    {
        Mock<IPeerCredentials> credentials = new();
        credentials.SetupGet(item => item.CurrentUser).Returns(424242);
        RuntimeLocations locations = new(new SystemRuntimeFolders(_ => null), credentials.Object, _ => null);

        string path = locations.SocketPath("default");

        try
        {
            Assert.Equal("/tmp/ctrl-424242/default.sock", path);
        }
        finally
        {
            Directory.Delete("/tmp/ctrl-424242", true);
        }
    }

    [Fact]
    public void ConfigurationAndStateFollowXdg()
    {
        RuntimeLocations locations = Locations(new() { ["XDG_CONFIG_HOME"] = "/c", ["XDG_STATE_HOME"] = "/s", ["HOME"] = "/h" });

        Assert.Equal("/c/ctrl/config.json", locations.ConfigurationFile);
        Assert.Equal("/s/ctrl", locations.StateDirectory);
    }

    [Fact]
    public void ConfigurationFallsBackToHome()
    {
        RuntimeLocations locations = Locations(new() { ["HOME"] = "/h" });

        Assert.Equal("/h/.config/ctrl/config.json", locations.ConfigurationFile);
        Assert.Equal("/h/.local/state/ctrl", locations.StateDirectory);
    }
}
