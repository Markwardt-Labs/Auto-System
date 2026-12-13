namespace Markwardt.ControlScript.Tests;

public sealed class ContextTests
{
    [Fact]
    public void InstanceEnvironmentStartsAsACopyOfTheRuntimeAndListsEveryName()
    {
        Dictionary<string, string> runtime = new() { ["PATH"] = "/bin", ["HOME"] = "/h", ["EDITOR"] = "vim", ["API_TOKEN"] = "abc" };
        InstanceEnvironment environment = new(runtime);
        environment.Set("MY_SECRET", "s");
        Assert.Equal("vim", environment.Get("EDITOR"));
        Assert.Equal("abc", environment.Get("API_TOKEN"));
        Assert.Equal(["API_TOKEN", "EDITOR", "HOME", "MY_SECRET", "PATH"], environment.GetAll().Keys);
        Assert.Equal(["API_TOKEN", "EDITOR", "HOME", "MY_SECRET", "PATH"], environment.Snapshot().Keys.Order(StringComparer.Ordinal));
        Assert.False(runtime.ContainsKey("MY_SECRET"));
        Assert.Null(new InstanceEnvironment(runtime).Get("MY_SECRET"));
    }

    [Fact]
    public void AnOrdinaryInstanceMayReachTheMachine()
    {
        IInstanceContext context = new UnitHost().Context(application: "notes");

        context.RequireMachine("Starting a program");

        Assert.False(context.IsIsolated);
        Assert.Equal("notes", context.ApplicationName);
    }

    [Fact]
    public void AnIsolatedInstanceRefusesToReachTheMachine()
    {
        IInstanceContext context = new UnitHost().Context(isolated: true);

        ScriptException error = Assert.Throws<ScriptException>(() => context.RequireMachine("Starting a program"));

        Assert.True(context.IsIsolated);
        Assert.Equal("PermissionError", error.Error.Kind.Name);
        Assert.StartsWith("Starting a program reaches the real machine", error.Error.Message, StringComparison.Ordinal);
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
        InstanceContext context = new("i", "/w", new InstanceEnvironment(new Dictionary<string, string>()), children.Object, resources.Object);
        await context.Stop();
        children.Verify(item => item.StopAll(It.IsAny<CancellationToken>()), Times.Once);
        resources.Verify(item => item.DisposeAll(), Times.Once);
        Assert.False(context.Console.IsAttached);
    }
}
