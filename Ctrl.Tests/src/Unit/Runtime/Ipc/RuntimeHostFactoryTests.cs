namespace Markwardt.ControlScript.Tests;

public sealed class RuntimeHostFactoryTests
{
    [Fact]
    public void UsesTheGivenManagerFactoryWithTheComposedOptions()
    {
        using HostFixture host = new();
        List<InstanceManagerOptions> seen = [];
        RuntimeHostFactory factory = new(created =>
        {
            seen.Add(created);
            return new FakeInstanceManager(created);
        });

        IRuntimeHost runtime = factory.Create(new RuntimeHostOptions { RuntimeName = "agent", Headless = true, Allow = ["Shell"], Folders = host.Folders });

        Assert.Equal("agent", seen[0].RuntimeName);
        Assert.True(seen[0].Headless);
        Assert.Contains("Shell", seen[0].Allow);
        Assert.NotNull(seen[0].Host);
        Assert.NotNull(seen[0].Router);
        Assert.Equal(Path.Combine(host.Folders.ConfigurationHome, "ctrl", "lib"), seen[0].LibraryDirectory);
        Assert.NotNull(runtime.Gateway);
        Assert.NotNull(runtime.Store);
        Assert.NotNull(runtime.Tooling);
        Assert.Same(seen[0].Host, runtime.Host);
    }

    [Fact]
    public void TheHostServicesRouteThroughTheSameRouterAsTheManager()
    {
        using HostFixture host = new();
        List<InstanceManagerOptions> seen = [];
        RuntimeHostFactory factory = new(created =>
        {
            seen.Add(created);
            return new FakeInstanceManager(created);
        });

        factory.Create(new RuntimeHostOptions { Folders = host.Folders });

        Assert.Same(seen[0].Router, seen[0].Host!.Accessor);
    }

    [Fact]
    public async Task DisposingTheRuntimeStopsAndDisposesTheManager()
    {
        using HostFixture host = new();
        Mock<IInstanceManager> manager = new();
        RuntimeHostFactory factory = new(_ => manager.Object);
        IRuntimeHost runtime = factory.Create(new RuntimeHostOptions { Folders = host.Folders });

        await runtime.DisposeAsync();

        manager.Verify(item => item.StopAll(It.IsAny<CancellationToken>()), Times.Once);
        manager.Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task TheDefaultManagerFactoryBuildsTheRealManager()
    {
        using HostFixture host = new();

        IRuntimeHost runtime = new RuntimeHostFactory().Create(new RuntimeHostOptions { RuntimeName = "agent", Headless = true, Folders = host.Folders });

        Assert.Equal("agent", runtime.Manager.RuntimeName);
        Assert.True(runtime.Manager.IsHeadless);
        await runtime.DisposeAsync();
    }
}
