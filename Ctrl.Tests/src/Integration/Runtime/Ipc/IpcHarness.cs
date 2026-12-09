namespace Markwardt.ControlScript.Tests;

internal sealed class IpcHarness : IAsyncDisposable
{
    public static async Task<IpcHarness> Start(bool headless = true, bool remoteControl = false, IpcLimits? limits = null, IPeerCredentials? credentials = null, bool realStore = false)
    {
        IpcHarness harness = new(limits ?? new IpcLimits());
        harness.Tooling = new IToolingServices.Factory().Create(harness.Host.Registry, new FileModuleSource(), new ScriptCatalog());
        IIpcEncoder encoder = new IpcEncoder(harness.Tooling.Diagnostics, new JsonFormat());
        IScriptChecker checker = new ScriptChecker(harness.Tooling, new RuntimeLocations(harness.Host.Folders, new PeerCredentials()));
        IpcMethodTable table = new();
        new HelloMethods(harness.Limits, "9.9.9", "test", headless).Register(table);
        new ToolingMethods(harness.Tooling, checker, encoder).Register(table);
        new InstanceMethods(harness.Gateway.Object, harness.Lifetime, encoder).Register(table);
        new LogMethods(harness.Gateway.Object, encoder).Register(table);
        new UiMethods(harness.Gateway.Object, new UiInputParser()).Register(table);
        harness.RealStore = new StoreAdmin(harness.Host.Services.Store, harness.Host.Services.StoreAccess, new StoreKeys());
        new StoreMethods(realStore ? harness.RealStore : harness.Store.Object).Register(table);
        harness.Server = new IpcServer(table, new RemoteControlPolicy(headless, remoteControl), credentials ?? new PeerCredentials(), new IpcWire(), harness.Limits);
        harness.SocketPath = harness.Folder.Combine("s.sock");
        harness.Server.Start(harness.SocketPath);
        return harness;
    }

    private IpcHarness(IpcLimits limits)
    {
        Limits = limits;
    }

    private readonly List<IIpcClient> clients = [];
    private readonly List<Socket> sockets = [];

    public TemporaryFolder Folder { get; } = new();

    public IpcLimits Limits { get; }

    public Mock<IInstanceGateway> Gateway { get; } = new();

    public Mock<IStoreAdmin> Store { get; } = new();

    public IStoreAdmin RealStore { get; private set; } = null!;

    public RuntimeLifetime Lifetime { get; } = new();

    public IpcServer Server { get; private set; } = null!;

    public string SocketPath { get; private set; } = string.Empty;

    public IToolingServices Tooling { get; private set; } = null!;

    public HostFixture Host { get; } = new();

    public async Task<IIpcClient> Client()
    {
        IIpcClient client = new IIpcClient.Factory().Create();
        await client.Connect(SocketPath);
        clients.Add(client);
        return client;
    }

    public async Task<RawConnection> Raw()
    {
        Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(SocketPath));
        sockets.Add(socket);
        return new RawConnection(socket);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (IIpcClient client in clients)
        {
            await client.DisposeAsync();
        }

        foreach (Socket socket in sockets)
        {
            socket.Dispose();
        }

        await Server.DisposeAsync();
        Host.Dispose();
        Folder.Dispose();
    }
}

internal sealed class RawConnection(Socket socket)
{
    private readonly NetworkStream stream = new(socket, false);
    private readonly byte[] buffer = new byte[1 << 16];
    private string pending = string.Empty;

    public async Task Send(string text)
        => await stream.WriteAsync(Encoding.UTF8.GetBytes(text));

    public async Task<string?> ReadLine(int timeoutMilliseconds = 5000)
    {
        using CancellationTokenSource timeout = new(timeoutMilliseconds);
        try
        {
            while (!pending.Contains('\n'))
            {
                int read = await stream.ReadAsync(buffer, timeout.Token);
                if (read == 0)
                {
                    return null;
                }

                pending += Encoding.UTF8.GetString(buffer, 0, read);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
            return null;
        }

        int index = pending.IndexOf('\n', StringComparison.Ordinal);
        string line = pending[..index];
        pending = pending[(index + 1)..];
        return line;
    }

    public async Task<JsonObject?> ReadMessage()
        => await ReadLine() is { } line ? JsonNode.Parse(line)!.AsObject() : null;

    public async Task<bool> IsClosed(int timeoutMilliseconds = 3000)
    {
        try
        {
            return await ReadLine(timeoutMilliseconds) is null;
        }
        catch (Exception exception) when (exception is IOException or SocketException)
        {
            return true;
        }
    }
}
