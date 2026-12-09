namespace Markwardt.ControlScript.Tests;

public sealed class RuntimeConnectorTests : IDisposable
{
    public RuntimeConnectorTests()
    {
        socket = folder.Combine("default.sock");
        lockFile = folder.Combine("default.lock");
        locations.Setup(item => item.SocketPath(It.IsAny<string>())).Returns(socket);
        locations.Setup(item => item.LockPath(It.IsAny<string>())).Returns(lockFile);
        clients.Setup(item => item.Create()).Returns(() =>
        {
            Mock<IIpcClient> client = new();
            client.Setup(item => item.Connect(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(() => up ? ValueTask.CompletedTask : throw new IpcException(IpcErrorCode.InternalError, "refused") { Transport = true });
            client.Setup(item => item.Call("hello", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).ReturnsAsync(JsonNode.Parse("""{"protocol":1}"""));
            created.Add(client);
            return client.Object;
        });
        launcher.Setup(item => item.Launch(It.IsAny<string>(), It.IsAny<RuntimeStart>())).Callback(() =>
        {
            File.WriteAllText(socket, string.Empty);
            up = true;
        });
    }

    private readonly TemporaryFolder folder = new();
    private readonly Mock<IRuntimeLocations> locations = new();
    private readonly Mock<IIpcClient.IFactory> clients = new();
    private readonly Mock<IDaemonLauncher> launcher = new();
    private readonly List<Mock<IIpcClient>> created = [];
    private bool up;
    private string socket;
    private string lockFile;

    public void Dispose()
        => folder.Dispose();

    private RuntimeConnector Connector()
        => new(locations.Object, clients.Object, launcher.Object, new IpcLimits());

    [Fact]
    public async Task TryConnectWithoutASocketFileIsNull()
    {
        Assert.Null(await Connector().TryConnect("default"));
        clients.Verify(item => item.Create(), Times.Never);
    }

    [Fact]
    public async Task TryConnectSaysHelloWithTheProtocolVersion()
    {
        File.WriteAllText(socket, string.Empty);
        up = true;

        IIpcClient? client = await Connector().TryConnect("default");

        Assert.NotNull(client);
        created[0].Verify(item => item.Call("hello", It.Is<JsonObject?>(parameters => parameters!["protocol"]!.GetValue<int>() == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TryConnectToADeadSocketIsNullAndDisposesTheClient()
    {
        File.WriteAllText(socket, string.Empty);

        IIpcClient? client = await Connector().TryConnect("default");

        Assert.Null(client);
        created[0].Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task TryConnectToAnotherUsersSocketIsUnreachable()
    {
        File.WriteAllText(socket, string.Empty);
        clients.Setup(item => item.Create()).Returns(() =>
        {
            Mock<IIpcClient> client = new();
            client.Setup(item => item.Connect(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IpcException(IpcErrorCode.ApplicationError, "another user", "PermissionError"));
            return client.Object;
        });

        await Assert.ThrowsAsync<RuntimeUnreachableException>(async () => await Connector().TryConnect("default"));
    }

    [Fact]
    public async Task ProtocolMismatchPropagatesAndDisposesTheClient()
    {
        File.WriteAllText(socket, string.Empty);
        up = true;
        clients.Setup(item => item.Create()).Returns(() =>
        {
            Mock<IIpcClient> client = new();
            client.Setup(item => item.Call("hello", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IpcException(IpcErrorCode.ApplicationError, "Protocol mismatch", "ValueError"));
            created.Add(client);
            return client.Object;
        });

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await Connector().TryConnect("default"));

        Assert.Contains("Protocol mismatch", failure.Message);
        created[0].Verify(item => item.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task InvalidRuntimeNamesAreUnreachable()
    {
        locations.Setup(item => item.SocketPath("Bad")).Throws(new InvalidOperationException("not a valid runtime name"));

        await Assert.ThrowsAsync<RuntimeUnreachableException>(async () => await Connector().TryConnect("Bad"));
    }

    [Fact]
    public async Task ConnectToARunningRuntimeDoesNotLaunchAnything()
    {
        File.WriteAllText(socket, string.Empty);
        up = true;

        IIpcClient client = await Connector().Connect("default", new RuntimeStart());

        Assert.NotNull(client);
        launcher.Verify(item => item.Launch(It.IsAny<string>(), It.IsAny<RuntimeStart>()), Times.Never);
    }

    [Fact]
    public async Task ConnectLaunchesWhenNothingListensAndWaitsForTheSocket()
    {
        RuntimeStart start = new() { Headless = true, Allow = ["Shell"] };

        IIpcClient client = await Connector().Connect("default", start);

        Assert.NotNull(client);
        launcher.Verify(item => item.Launch("default", start), Times.Once);
    }

    [Fact]
    public async Task ConcurrentConnectsLaunchExactlyOneRuntime()
    {
        RuntimeConnector connector = Connector();

        IIpcClient[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => await connector.Connect("default", new RuntimeStart())));

        Assert.Equal(8, results.Length);
        launcher.Verify(item => item.Launch(It.IsAny<string>(), It.IsAny<RuntimeStart>()), Times.Once);
    }

    [Fact]
    public async Task LaunchFailureIsUnreachable()
    {
        launcher.Setup(item => item.Launch(It.IsAny<string>(), It.IsAny<RuntimeStart>())).Throws(new RuntimeUnreachableException("cannot start"));

        RuntimeUnreachableException failure = await Assert.ThrowsAsync<RuntimeUnreachableException>(async () => await Connector().Connect("default", new RuntimeStart()));

        Assert.Equal("cannot start", failure.Message);
    }

    [Fact]
    public async Task ConnectDoesNotWaitOnALockHeldByAnotherProcessForever()
    {
        using FileStream held = new(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Connector().Connect("default", new RuntimeStart(), cancellation.Token));

        launcher.Verify(item => item.Launch(It.IsAny<string>(), It.IsAny<RuntimeStart>()), Times.Never);
    }

    [Fact]
    public async Task AnotherClientThatStartedTheRuntimeWhileWaitingForTheLockIsReused()
    {
        FileStream held = new(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        Task<IIpcClient> connecting = Connector().Connect("default", new RuntimeStart()).AsTask();
        await Task.Delay(150);
        File.WriteAllText(socket, string.Empty);
        up = true;
        await held.DisposeAsync();

        IIpcClient client = await connecting.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.NotNull(client);
        launcher.Verify(item => item.Launch(It.IsAny<string>(), It.IsAny<RuntimeStart>()), Times.Never);
    }
}
