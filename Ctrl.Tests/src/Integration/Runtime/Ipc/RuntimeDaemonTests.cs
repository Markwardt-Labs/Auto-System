#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class RuntimeDaemonTests : IDisposable
{
    public RuntimeDaemonTests()
    {
        variables["HOME"] = host.Home;
        variables["XDG_CONFIG_HOME"] = host.Folder.Combine("home", ".config");
        variables["XDG_RUNTIME_DIR"] = host.Folder.Combine("run");
        Directory.CreateDirectory(variables["XDG_RUNTIME_DIR"]);
        IRuntimeFolders folders = new SystemRuntimeFolders(variables.GetValueOrDefault);
        locations = new RuntimeLocations(folders, new PeerCredentials(), variables.GetValueOrDefault);
        manager.SetupGet(item => item.Instances).Returns([]);
        manager.Setup(item => item.FindAll(It.IsAny<string>())).Returns([]);
        hosts.Setup(item => item.Create(It.IsAny<RuntimeHostOptions>())).Returns<RuntimeHostOptions>(options =>
        {
            created.Add(options);
            IToolingServices tooling = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
            IJsonFormat json = new JsonFormat();
            IIpcEncoder encoder = new IpcEncoder(tooling.Diagnostics, json);
            IInstanceGateway gateway = new InstanceManagerGateway(manager.Object, encoder, json, folders, locations);
            return new RuntimeHost(manager.Object, host.Services, host.Registry, tooling, gateway, new StoreAdmin(host.Services.Store, host.Services.StoreAccess, new StoreKeys()), encoder);
        });
    }

    private readonly HostFixture host = new();
    private readonly Mock<IInstanceManager> manager = new();
    private readonly Mock<IRuntimeHostFactory> hosts = new();
    private readonly List<RuntimeHostOptions> created = [];
    private readonly StringWriter error = new();
    private readonly IRuntimeLocations locations;
    private readonly Dictionary<string, string> variables = [];

    public void Dispose()
        => host.Dispose();

    private RuntimeDaemon Daemon()
        => new(hosts.Object, locations, new ProcessHardening(), error, "9.9.9");

    private async Task<IIpcClient> ConnectWhenUp(string runtime)
    {
        string socket = locations.SocketPath(runtime);
        for (int attempt = 0; attempt < 200; attempt++)
        {
            if (File.Exists(socket))
            {
                IIpcClient client = new IIpcClient.Factory().Create();
                try
                {
                    await client.Connect(socket);
                    return client;
                }
                catch (IpcException)
                {
                    await client.DisposeAsync();
                }
            }

            await Task.Delay(25);
        }

        throw new TimeoutException("the daemon did not come up");
    }

    [Fact]
    public async Task ServesTheProtocolAndStopsOnShutdown()
    {
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "agent", Headless = true }).AsTask();
        await using IIpcClient client = await ConnectWhenUp("agent");

        JsonNode? hello = await client.Call("hello", new JsonObject { ["protocol"] = 1 });
        JsonNode? shutdown = await client.Call("shutdown");
        int exit = await running.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("agent", hello!["runtime"]!.GetValue<string>());
        Assert.True(hello["headless"]!.GetValue<bool>());
        Assert.Equal("9.9.9", hello["runtimeVersion"]!.GetValue<string>());
        Assert.Equal("ok", shutdown!.GetValue<string>());
        Assert.Equal(0, exit);
        Assert.False(File.Exists(locations.SocketPath("agent")));
        manager.Verify(item => item.StopAll(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancellationStopsTheRuntime()
    {
        using CancellationTokenSource cancellation = new();
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "default", Headless = true }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("default");

        await cancellation.CancelAsync();
        int exit = await running.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(0, exit);
        Assert.False(File.Exists(locations.SocketPath("default")));
    }

    [Fact]
    public async Task PassesTheOptionsToTheHostFactory()
    {
        using CancellationTokenSource cancellation = new();
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "agent", Headless = true, Allow = ["Shell"] }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("agent");
        await cancellation.CancelAsync();
        await running;

        Assert.Equal("agent", created[0].RuntimeName);
        Assert.True(created[0].Headless);
        Assert.Equal(["Shell"], created[0].Allow);
    }

    [Fact]
    public async Task ASecondRuntimeOfTheSameNameFailsToListen()
    {
        using CancellationTokenSource cancellation = new();
        Task<int> first = Daemon().Run(new RuntimeHostOptions { RuntimeName = "agent", Headless = true }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("agent");

        int exit = await Daemon().Run(new RuntimeHostOptions { RuntimeName = "agent", Headless = true });

        Assert.Equal(1, exit);
        Assert.Contains("could not listen", error.ToString());
        await cancellation.CancelAsync();
        await first;
    }

    [Fact]
    public async Task TheSocketIsPrivate()
    {
        using CancellationTokenSource cancellation = new();
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "agent", Headless = true }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("agent");

        UnixFileMode mode = File.GetUnixFileMode(locations.SocketPath("agent"));
        await cancellation.CancelAsync();
        await running;

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
    }

    [Fact]
    public async Task RemoteControlIsRefusedOnTheDefaultRuntimeByDefault()
    {
        using CancellationTokenSource cancellation = new();
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "default", Headless = false }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("default");

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("eval", new JsonObject { ["code"] = "1" }));
        await cancellation.CancelAsync();
        await running;

        Assert.Equal("PermissionError", failure.Kind);
    }

    [Fact]
    public async Task ConfigRemoteControlTrueAllowsGuardedMethods()
    {
        host.Folder.Write(Path.Combine("home", ".config", "ctrl", "config.json"), """{"remoteControl": true}""");
        Mock<IInstance> instance = new();
        instance.SetupGet(item => item.Id).Returns("i1");
        instance.Setup(item => item.Evaluate("1 + 1", It.IsAny<CancellationToken>())).ReturnsAsync(new IntegerValue(2));
        manager.Setup(item => item.Find("i1")).Returns(instance.Object);
        using CancellationTokenSource cancellation = new();
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "default", Headless = false }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("default");

        JsonNode? result = await client.Call("eval", new JsonObject { ["code"] = "1 + 1", ["instance"] = "i1" });
        await cancellation.CancelAsync();
        await running;

        Assert.Equal(2, result!["value"]!.GetValue<int>());
    }

    [Fact]
    public async Task ConfigWithRemoteControlFalseOrBrokenJsonKeepsItRefused()
    {
        host.Folder.Write(Path.Combine("home", ".config", "ctrl", "config.json"), "{ not json");
        using CancellationTokenSource cancellation = new();
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "default", Headless = false }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("default");

        await Assert.ThrowsAsync<IpcException>(async () => await client.Call("store", new JsonObject { ["action"] = "list" }));
        await cancellation.CancelAsync();
        await running;
    }

    [Fact]
    public async Task ListsInstancesThroughTheManager()
    {
        Mock<IInstance> instance = new();
        instance.SetupGet(item => item.Id).Returns("i1");
        instance.SetupGet(item => item.Name).Returns("Todo");
        instance.SetupGet(item => item.File).Returns("/a.ctrl");
        instance.SetupGet(item => item.Status).Returns(InstanceStatus.Running);
        instance.SetupGet(item => item.StartedAt).Returns(DateTimeOffset.UtcNow);
        manager.SetupGet(item => item.Instances).Returns([instance.Object]);
        using CancellationTokenSource cancellation = new();
        Task<int> running = Daemon().Run(new RuntimeHostOptions { RuntimeName = "default", Headless = true }, cancellation.Token).AsTask();
        await using IIpcClient client = await ConnectWhenUp("default");

        JsonNode? result = await client.Call("list");
        await cancellation.CancelAsync();
        await running;

        Assert.Equal("i1", result!["instances"]![0]!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task AnInvalidRuntimeNameIsUnreachable()
    {
        int exit = await Daemon().Run(new RuntimeHostOptions { RuntimeName = "Bad Name" });

        Assert.Equal(69, exit);
        Assert.Contains("not a valid runtime name", error.ToString());
    }
}
