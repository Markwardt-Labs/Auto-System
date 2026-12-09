namespace Markwardt.AutoSystem.Tests;

/// <summary>A stand-in for the compositor's control socket that answers commands from a handler and can push events.</summary>
public sealed class FakeCompositorServer : IAsyncDisposable
{
    /// <summary>Creates and starts the server.</summary>
    /// <param name="path">The socket path.</param>
    /// <param name="handler">Builds the response to a command.</param>
    public FakeCompositorServer(string path, Func<JsonObject, JsonObject> handler)
    {
        this.handler = handler;
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(1);
        loop = Task.Run(Serve);
    }

    private readonly Socket listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly Func<JsonObject, JsonObject> handler;
    private readonly TaskCompletionSource<NetworkStream> connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task loop;
    private readonly List<JsonObject> received = [];
    private Socket? accepted;

    /// <summary>Gets the commands received so far.</summary>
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

    /// <summary>Pushes an event to the connected client.</summary>
    /// <param name="json">The event.</param>
    public async Task Push(JsonObject json)
    {
        NetworkStream stream = await connected.Task;
        await stream.WriteAsync(Encoding.UTF8.GetBytes(json.ToJsonString() + "\n"));
    }

    /// <inheritdoc />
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
            while (await reader.ReadLineAsync() is string line)
            {
                JsonObject request = JsonNode.Parse(line)!.AsObject();
                lock (received)
                {
                    received.Add(request);
                }

                JsonObject response = handler(request);
                response["id"] = request["id"]!.DeepClone();
                await stream.WriteAsync(Encoding.UTF8.GetBytes(response.ToJsonString() + "\n"));
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException)
        {
        }
    }
}
