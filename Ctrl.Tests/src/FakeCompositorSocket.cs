namespace Markwardt.ControlScript.Tests;

internal sealed class FakeCompositorSocket : IAsyncDisposable
{
    private readonly Socket listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly TaskCompletionSource<NetworkStream> connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<JsonObject> received = [];
    private readonly Task loop;
    private Socket? accepted;

    public FakeCompositorSocket(string path)
    {
        Path = path;
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(1);
        loop = Task.Run(Serve);
    }

    public string Path { get; }

    public Func<JsonObject, JsonObject> Handler { get; set; } = _ => new JsonObject { ["ok"] = true };

    public IReadOnlyList<JsonObject> Received
    {
        get
        {
            lock (received)
            {
                return [.. received];
            }
        }
    }

    public IReadOnlyList<string> Commands
        => [.. Received.Select(request => request["cmd"]!.GetValue<string>())];

    public async Task Push(JsonObject message)
    {
        NetworkStream stream = await connected.Task;
        await stream.WriteAsync(Encoding.UTF8.GetBytes(message.ToJsonString() + "\n"));
    }

    public void Disconnect()
        => accepted?.Dispose();

    public async ValueTask DisposeAsync()
    {
        listener.Dispose();
        accepted?.Dispose();
        await Task.WhenAny(loop, Task.Delay(1000));
    }

    private async Task Serve()
    {
        try
        {
            using Socket client = await listener.AcceptAsync();
            accepted = client;
            await using NetworkStream stream = new(client);
            connected.TrySetResult(stream);
            using StreamReader reader = new(stream);
            while (await reader.ReadLineAsync() is { } line)
            {
                JsonObject request = JsonNode.Parse(line)!.AsObject();
                lock (received)
                {
                    received.Add(request);
                }

                JsonObject reply = Handler(request);
                reply["id"] = request["id"]!.DeepClone();
                await stream.WriteAsync(Encoding.UTF8.GetBytes(reply.ToJsonString() + "\n"));
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or SocketException)
        {
        }
    }
}
