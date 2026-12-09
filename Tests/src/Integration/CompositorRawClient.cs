namespace Markwardt.AutoSystem.Tests;

/// <summary>A bare control socket connection that sends and returns raw JSON, for commands the typed client does not expose.</summary>
public sealed class CompositorRawClient : IAsyncDisposable
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<long, TaskCompletionSource<JsonObject>> pending = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<JsonObject> events = new();
    private readonly Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    private readonly NetworkStream stream;
    private readonly Task reader;
    private long nextId;

    private CompositorRawClient(string path)
    {
        socket.Connect(new UnixDomainSocketEndPoint(path));
        stream = new NetworkStream(socket, ownsSocket: false);
        reader = Task.Run(ReadLoop);
    }

    /// <summary>Connects to the control socket.</summary>
    /// <param name="harness">The running compositor.</param>
    public static CompositorRawClient Connect(CompositorHarness harness)
        => new(Path.Combine(harness.RunDirectory, "auto-system.sock"));

    /// <summary>Sends a command and returns the whole response, including a false ok.</summary>
    /// <param name="command">The command name.</param>
    /// <param name="arguments">The other fields.</param>
    public async Task<JsonObject> Send(string command, JsonObject? arguments = null)
    {
        long id = Interlocked.Increment(ref nextId);
        JsonObject request = arguments ?? [];
        request["cmd"] = command;
        request["id"] = id;
        TaskCompletionSource<JsonObject> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = completion;
        await stream.WriteAsync(Encoding.UTF8.GetBytes(request.ToJsonString() + "\n"));
        return await completion.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    /// <summary>Sends a command that must succeed.</summary>
    /// <param name="command">The command name.</param>
    /// <param name="arguments">The other fields.</param>
    public async Task<JsonObject> Ok(string command, JsonObject? arguments = null)
    {
        JsonObject response = await Send(command, arguments);
        Assert.True(response["ok"]!.GetValue<bool>(), response.ToJsonString());
        return response;
    }

    /// <summary>Sends a command that must fail and returns the error text.</summary>
    /// <param name="command">The command name.</param>
    /// <param name="arguments">The other fields.</param>
    public async Task<string> Fails(string command, JsonObject? arguments = null)
    {
        JsonObject response = await Send(command, arguments);
        Assert.False(response["ok"]!.GetValue<bool>(), response.ToJsonString());
        return response["error"]!.GetValue<string>();
    }

    /// <summary>Grabs a hotkey.</summary>
    /// <param name="hotkey">The client-chosen identifier.</param>
    /// <param name="key">The key name.</param>
    /// <param name="modifiers">The modifier names.</param>
    public async Task<JsonObject> Grab(int hotkey, string key, params string[] modifiers)
        => await Send("grab_hotkey", new JsonObject { ["hotkey"] = hotkey, ["key"] = key, ["modifiers"] = new JsonArray([.. modifiers.Select(m => (JsonNode)JsonValue.Create(m)!)]) });

    /// <summary>Waits for the next event of a kind.</summary>
    /// <param name="name">The event name.</param>
    /// <param name="milliseconds">How long to wait.</param>
    public async Task<JsonObject?> NextEvent(string name, int milliseconds = 5000)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < deadline)
        {
            while (events.TryDequeue(out JsonObject? candidate))
            {
                if (candidate["event"]?.GetValue<string>() == name)
                {
                    return candidate;
                }
            }

            await Task.Delay(20);
        }

        return null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        socket.Shutdown(SocketShutdown.Both);
        socket.Dispose();
        await reader;
    }

    private async Task ReadLoop()
    {
        try
        {
            using StreamReader lines = new(stream, Encoding.UTF8);
            while (await lines.ReadLineAsync() is string line)
            {
                JsonObject message = JsonNode.Parse(line)!.AsObject();
                if (message["id"] is JsonNode id && pending.TryRemove(id.GetValue<long>(), out TaskCompletionSource<JsonObject>? completion))
                {
                    completion.SetResult(message);
                }
                else
                {
                    events.Enqueue(message);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or SocketException)
        {
        }
    }
}
