namespace Markwardt.ControlScript;

/// <summary>
/// The connection of the runtime to the Auto System compositor: line-delimited Json requests and replies over a Unix socket, with the pushed events fanned out to subscribers and hotkey events routed to their handlers.
/// </summary>
internal interface ICompositorLink : IAsyncDisposable
{
    /// <summary>
    /// Gets the path of the compositor's control socket.
    /// </summary>
    string SocketPath { get; }

    /// <summary>
    /// Tells whether the control socket exists, so the session is an Auto System session.
    /// </summary>
    bool Exists { get; }

    /// <summary>
    /// Sends one command and waits for its reply, connecting first when needed.
    /// </summary>
    /// <param name="command">The <c>cmd</c> value.</param>
    /// <param name="arguments">The other fields of the request, or <see langword="null" /> for none.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The reply object without its <c>id</c>.</returns>
    /// <exception cref="ScriptException">A <c>ProcessError</c> when the compositor refuses the command or cannot be reached.</exception>
    ValueTask<JsonObject> Call(string command, IReadOnlyDictionary<string, object?>? arguments = null, CancellationToken cancellation = default);

    /// <summary>
    /// Starts receiving the compositor's pushed events.
    /// </summary>
    /// <param name="cancellation">Cancels the subscription request.</param>
    /// <returns>The subscription; disposing it stops the delivery.</returns>
    ValueTask<ICompositorSubscription> Subscribe(CancellationToken cancellation = default);

    /// <summary>
    /// Grabs a key combination for this runtime.
    /// </summary>
    /// <param name="key">The compositor key name.</param>
    /// <param name="modifiers">The compositor modifier names.</param>
    /// <param name="pressed">Called each time the combination is pressed.</param>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>The registration; disposing it releases the grab.</returns>
    ValueTask<IAsyncDisposable> Grab(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default);
}

/// <summary>
/// A stream of the compositor's pushed events.
/// </summary>
internal interface ICompositorSubscription : IAsyncDisposable
{
    /// <summary>
    /// Waits for the next event.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The event object, or <see langword="null" /> when the connection ended.</returns>
    ValueTask<JsonObject?> Next(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="environment">The runtime's environment variables.</param>
/// <param name="connectTimeout">How long to keep retrying while the compositor starts, or <see langword="null" /> for five seconds.</param>
internal sealed class CompositorLink(IReadOnlyDictionary<string, string> environment, TimeSpan? connectTimeout = null) : ICompositorLink
{
    private readonly SemaphoreSlim sending = new(1, 1);
    private readonly SemaphoreSlim connecting = new(1, 1);
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonObject>> pending = new();
    private readonly ConcurrentDictionary<int, Func<ValueTask>> hotkeys = new();
    private readonly List<Subscription> subscriptions = [];
    private readonly TimeSpan retryFor = connectTimeout ?? TimeSpan.FromSeconds(5);
    private Socket? socket;
    private NetworkStream? stream;
    private Task? reader;
    private long nextId;
    private int nextHotkey;
    private bool subscribed;

    /// <inheritdoc />
    public string SocketPath => environment.GetValueOrDefault("AUTOSYS_IPC_SOCKET") is { Length: > 0 } configured ? configured : Path.Combine(environment.GetValueOrDefault("XDG_RUNTIME_DIR") ?? $"/run/user/{Environment.UserName}", "auto-system.sock");

    /// <inheritdoc />
    public bool Exists => File.Exists(SocketPath);

    private async ValueTask Connect(CancellationToken cancellation)
    {
        await connecting.WaitAsync(cancellation);
        try
        {
            if (stream is not null)
            {
                return;
            }

            DateTime deadline = DateTime.UtcNow + retryFor;
            while (true)
            {
                Socket candidate = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try
                {
                    await candidate.ConnectAsync(new UnixDomainSocketEndPoint(SocketPath), cancellation);
                    socket = candidate;
                    stream = new NetworkStream(candidate, false);
                    reader = Task.Run(() => Read(stream), CancellationToken.None);
                    return;
                }
                catch (SocketException) when (DateTime.UtcNow < deadline)
                {
                    candidate.Dispose();
                    await Task.Delay(100, cancellation);
                }
                catch (SocketException exception)
                {
                    candidate.Dispose();
                    throw ScriptException.ProcessError($"Cannot connect to the compositor at {SocketPath}: {exception.Message}");
                }
            }
        }
        finally
        {
            connecting.Release();
        }
    }

    private async Task Read(NetworkStream source)
    {
        try
        {
            using StreamReader lines = new(source, new UTF8Encoding(false));
            while (await lines.ReadLineAsync() is { } line)
            {
                if (JsonNode.Parse(line) is not JsonObject message)
                {
                    continue;
                }

                if (message["id"] is JsonNode idNode && idNode.GetValueKind() == JsonValueKind.Number && pending.TryRemove(idNode.GetValue<long>(), out TaskCompletionSource<JsonObject>? waiter))
                {
                    waiter.TrySetResult(message);
                }
                else if (message["event"]?.GetValue<string>() is { } name)
                {
                    await Dispatch(name, message);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or JsonException or SocketException)
        {
        }
        finally
        {
            Drop(source);
        }
    }

    private async ValueTask Dispatch(string name, JsonObject message)
    {
        if (name == "hotkey" && message["hotkey"]?.GetValue<int>() is int identifier && hotkeys.TryGetValue(identifier, out Func<ValueTask>? handler))
        {
            try
            {
                await handler();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                Debug.WriteLine($"A hotkey handler failed: {exception.Message}");
            }

            return;
        }

        Subscription[] targets;
        lock (subscriptions)
        {
            targets = [.. subscriptions];
        }

        foreach (Subscription target in targets)
        {
            target.Push(message);
        }
    }

    private void Drop(NetworkStream source)
    {
        if (stream != source)
        {
            return;
        }

        stream = null;
        subscribed = false;
        socket?.Dispose();
        socket = null;
        foreach (KeyValuePair<long, TaskCompletionSource<JsonObject>> entry in pending)
        {
            if (pending.TryRemove(entry.Key, out TaskCompletionSource<JsonObject>? waiter))
            {
                waiter.TrySetException(ScriptException.ProcessError("The compositor closed the connection"));
            }
        }

        lock (subscriptions)
        {
            foreach (Subscription subscription in subscriptions)
            {
                subscription.Finish();
            }

            subscriptions.Clear();
        }
    }

    private async ValueTask<JsonObject> Send(string command, IReadOnlyDictionary<string, object?>? arguments, CancellationToken cancellation)
    {
        await Connect(cancellation);
        long identifier = Interlocked.Increment(ref nextId);
        TaskCompletionSource<JsonObject> waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[identifier] = waiter;
        JsonObject request = new() { ["cmd"] = command, ["id"] = identifier };
        if (arguments is not null)
        {
            foreach (KeyValuePair<string, object?> argument in arguments)
            {
                request[argument.Key] = JsonSerializer.SerializeToNode(argument.Value);
            }
        }

        byte[] line = Encoding.UTF8.GetBytes(request.ToJsonString() + "\n");
        await sending.WaitAsync(cancellation);
        try
        {
            NetworkStream? target = stream ?? throw ScriptException.ProcessError("The compositor closed the connection");
            await target.WriteAsync(line, cancellation);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or SocketException)
        {
            pending.TryRemove(identifier, out _);
            throw ScriptException.ProcessError($"Cannot send to the compositor: {exception.Message}");
        }
        finally
        {
            sending.Release();
        }

        using CancellationTokenRegistration registration = cancellation.Register(() => waiter.TrySetCanceled(cancellation));
        return await waiter.Task;
    }

    /// <inheritdoc />
    public async ValueTask<JsonObject> Call(string command, IReadOnlyDictionary<string, object?>? arguments = null, CancellationToken cancellation = default)
    {
        JsonObject reply = await Send(command, arguments, cancellation);
        if (reply["ok"]?.GetValue<bool>() != true)
        {
            throw ScriptException.ProcessError($"The compositor refused {command}: {reply["error"]?.GetValue<string>() ?? "no reason given"}");
        }

        reply.Remove("id");
        return reply;
    }

    /// <inheritdoc />
    public async ValueTask<ICompositorSubscription> Subscribe(CancellationToken cancellation = default)
    {
        Subscription subscription = new(this);
        lock (subscriptions)
        {
            subscriptions.Add(subscription);
        }

        if (!subscribed)
        {
            await Call("subscribe", null, cancellation);
            subscribed = true;
        }

        return subscription;
    }

    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable> Grab(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default)
    {
        int identifier = Interlocked.Increment(ref nextHotkey);
        hotkeys[identifier] = pressed;
        try
        {
            await Call("grab_hotkey", new Dictionary<string, object?> { ["hotkey"] = identifier, ["key"] = key, ["modifiers"] = modifiers }, cancellation);
        }
        catch
        {
            hotkeys.TryRemove(identifier, out _);
            throw;
        }

        return new Release(async () =>
        {
            hotkeys.TryRemove(identifier, out _);
            try
            {
                await Call("ungrab_hotkey", new Dictionary<string, object?> { ["hotkey"] = identifier });
            }
            catch (ScriptException)
            {
            }
        });
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        NetworkStream? current = stream;
        if (current is not null)
        {
            Drop(current);
            current.Dispose();
        }

        if (reader is not null)
        {
            await Task.WhenAny(reader, Task.Delay(500));
        }
    }

    private void Remove(Subscription subscription)
    {
        lock (subscriptions)
        {
            subscriptions.Remove(subscription);
        }
    }

    private sealed class Release(Func<ValueTask> release) : IAsyncDisposable
    {
        private int released;

        public ValueTask DisposeAsync()
            => Interlocked.Exchange(ref released, 1) == 0 ? release() : ValueTask.CompletedTask;
    }

    private sealed class Subscription(CompositorLink owner) : ICompositorSubscription
    {
        private readonly Channel<JsonObject> events = Channel.CreateUnbounded<JsonObject>();

        public void Push(JsonObject message)
            => events.Writer.TryWrite(message);

        public void Finish()
            => events.Writer.TryComplete();

        public async ValueTask<JsonObject?> Next(CancellationToken cancellation = default)
        {
            try
            {
                return await events.Reader.ReadAsync(cancellation);
            }
            catch (ChannelClosedException)
            {
                return null;
            }
        }

        public ValueTask DisposeAsync()
        {
            owner.Remove(this);
            events.Writer.TryComplete();
            return ValueTask.CompletedTask;
        }
    }
}
