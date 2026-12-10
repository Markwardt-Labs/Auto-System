namespace Markwardt.ControlScript.Tests;

public sealed class ContextTests
{
    private readonly EnvironmentFilter filter = new();

    [Theory]
    [InlineData("API_TOKEN", true)]
    [InlineData("my_secret", true)]
    [InlineData("SSH_AUTH_KEY", true)]
    [InlineData("DB_PASSWORD", true)]
    [InlineData("monkey", true)]
    [InlineData("PATH", false)]
    [InlineData("HOME", false)]
    [InlineData("LANG", false)]
    public void SecretLookingNamesAreRecognized(string name, bool secret)
        => Assert.Equal(secret, filter.IsSecret(name));

    [Fact]
    public void ReductionKeepsOnlyTheInheritedNames()
    {
        Dictionary<string, string> source = new()
        {
            ["HOME"] = "/h",
            ["PATH"] = "/bin",
            ["LANG"] = "C",
            ["DISPLAY"] = ":0",
            ["WAYLAND_DISPLAY"] = "w",
            ["DBUS_SESSION_BUS_ADDRESS"] = "unix:x",
            ["XDG_RUNTIME_DIR"] = "/run",
            ["XDG_SESSION_TOKEN"] = "t",
            ["AWS_SECRET_ACCESS_KEY"] = "k",
            ["EDITOR"] = "vim",
            ["SSH_AUTH_SOCK"] = "/s",
            ["USER"] = "u",
            ["AUTOSYS_DATA"] = "/var",
        };
        Assert.Equal(["AUTOSYS_DATA", "DBUS_SESSION_BUS_ADDRESS", "DISPLAY", "HOME", "LANG", "PATH", "WAYLAND_DISPLAY", "XDG_RUNTIME_DIR"], filter.Reduce(source).Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void InstanceEnvironmentStartsReducedAndKeepsExplicitSecretsOutOfListings()
    {
        InstanceEnvironment environment = new(filter, new Dictionary<string, string> { ["PATH"] = "/bin", ["HOME"] = "/h", ["EDITOR"] = "vim" });
        Assert.Equal("/bin", environment.Get("PATH"));
        Assert.Null(environment.Get("EDITOR"));
        environment.Set("MY_TOKEN", "abc");
        environment.Set("PLAIN", "1");
        Assert.Equal("abc", environment.Get("MY_TOKEN"));
        Assert.Equal(["HOME", "PATH", "PLAIN"], environment.GetAll().Keys);
        Assert.Equal(["HOME", "MY_TOKEN", "PATH", "PLAIN"], environment.Snapshot().Keys.Order(StringComparer.Ordinal));
        InstanceEnvironment other = new(filter, new Dictionary<string, string> { ["PATH"] = "/bin" });
        Assert.Null(other.Get("PLAIN"));
    }

    [Fact]
    public async Task ResourceScopeReleasesEverythingOnceAndSkipsReleasedResources()
    {
        ResourceScope scope = new();
        Mock<IAsyncDisposable> kept = new();
        Mock<IAsyncDisposable> released = new();
        Mock<IAsyncDisposable> failing = new();
        failing.Setup(item => item.DisposeAsync()).Throws(new IOException("boom"));
        scope.Track(kept.Object);
        scope.Track(released.Object);
        scope.Track(failing.Object);
        scope.Release(released.Object);
        await scope.DisposeAll();
        await scope.DisposeAll();
        kept.Verify(item => item.DisposeAsync(), Times.Once);
        failing.Verify(item => item.DisposeAsync(), Times.Once);
        released.Verify(item => item.DisposeAsync(), Times.Never);
    }

    [Fact]
    public async Task AccessorFlowsTheContextThroughAwaitsAndRestoresIt()
    {
        UnitHost host = new();
        IInstanceContext one = host.Context(name: "one");
        IInstanceContext two = host.Context(name: "two");
        Assert.Throws<InvalidOperationException>(() => host.Accessor.Current);
        using (host.Accessor.Enter(one))
        {
            await Task.Delay(5);
            Assert.Same(one, host.Accessor.Current);
            using (host.Accessor.Enter(two))
            {
                Assert.Same(two, host.Accessor.Current);
            }

            Assert.Same(one, host.Accessor.Current);
            Assert.Equal("two", await Task.Run(async () =>
            {
                using (host.Accessor.Enter(two))
                {
                    await Task.Yield();
                    return host.Accessor.Current.Name;
                }
            }));
        }

        Assert.Throws<InvalidOperationException>(() => host.Accessor.Current);
    }

    [Fact]
    public void InstancePathContextUsesTheCurrentInstance()
    {
        UnitHost host = new();
        Mock<IRuntimeFolders> folders = new();
        folders.SetupGet(item => item.HomeDirectory).Returns("/home/x");
        InstancePathContext paths = new(host.Accessor, folders.Object);
        using (host.Accessor.Enter(host.Context()))
        {
            Assert.Equal("/work", paths.WorkingDirectory);
            Assert.Equal("/home/x", paths.HomeDirectory);
            Assert.Equal("/", paths.ResolveSymbolicLinks("/"));
        }
    }

    [Fact]
    public async Task StoppingAContextTerminatesChildrenAndReleasesResources()
    {
        Mock<IChildProcessScope> children = new();
        Mock<IResourceScope> resources = new();
        UnitHost host = new();
        InstanceContext context = new("i", "/w", host.Gate(), new InstanceEnvironment(filter, new Dictionary<string, string>()), children.Object, resources.Object);
        await context.Stop();
        children.Verify(item => item.StopAll(It.IsAny<CancellationToken>()), Times.Once);
        resources.Verify(item => item.DisposeAll(), Times.Once);
        Assert.False(context.Console.IsAttached);
    }
}
