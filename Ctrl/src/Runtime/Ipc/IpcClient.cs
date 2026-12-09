namespace Markwardt.ControlScript;

/// <summary>
/// The client side of the local protocol: one connection to a runtime socket.
/// </summary>
internal interface IIpcClient : IAsyncDisposable
{
    /// <summary>
    /// Raised for every notification the runtime sends, with the method and the parameters.
    /// </summary>
    event Action<string, JsonObject>? Notified;

    /// <summary>
    /// Gets a task that completes when the connection closes.
    /// </summary>
    Task Closed { get; }

    /// <summary>
    /// Connects to a runtime socket, checking that the server runs as the same user before anything is sent.
    /// </summary>
    /// <param name="socketPath">The socket path.</param>
    /// <param name="cancellation">A token cancelling the connect.</param>
    /// <returns>A task that completes when the connection is ready.</returns>
    /// <exception cref="IpcException">The socket cannot be reached or belongs to another user.</exception>
    ValueTask Connect(string socketPath, CancellationToken cancellation = default);

    /// <summary>
    /// Calls a method and waits for the result.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="parameters">The named parameters.</param>
    /// <param name="cancellation">A token cancelling the wait.</param>
    /// <returns>The <c>result</c> of the response.</returns>
    /// <exception cref="IpcException">The runtime answered with an error.</exception>
    ValueTask<JsonNode?> Call(string method, JsonObject? parameters = null, CancellationToken cancellation = default);

    /// <summary>
    /// Creates clients.
    /// </summary>
    internal interface IFactory
    {
        /// <summary>
        /// Creates a client that is not connected yet.
        /// </summary>
        /// <returns>The client.</returns>
        IIpcClient Create();
    }

    /// <inheritdoc />
    internal sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IIpcClient Create()
            => new IpcClient(new PeerCredentials(), new IpcWire(), new IpcLimits());
    }
}

/// <inheritdoc />
internal sealed class IpcClient(IPeerCredentials credentials, IIpcWire wire, IpcLimits limits) : IIpcClient
{
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonObject>> pending = new();
    private readonly SemaphoreSlim writeGate = new(1, 1);
    private readonly CancellationTokenSource closing = new();
    private readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private NetworkStream? stream;
    private Task? reading;
    private long nextId;

    /// <inheritdoc />
    public event Action<string, JsonObject>? Notified;

    /// <inheritdoc />
    public Task Closed => closed.Task;

    /// <inheritdoc />
    public async ValueTask Connect(string socketPath, CancellationToken cancellation = default)
    {
        Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellation);
        }
        catch (Exception exception) when (exception is SocketException or IOException)
        {
            socket.Dispose();
            throw new IpcException(IpcErrorCode.InternalError, $"Cannot connect to the runtime at {socketPath}: {exception.Message}") { Transport = true };
        }

        if (credentials.PeerUser(socket) != credentials.CurrentUser)
        {
            socket.Dispose();
            throw new IpcException(IpcErrorCode.ApplicationError, $"The socket {socketPath} belongs to another user, so nothing was sent", "PermissionError");
        }

        stream = new NetworkStream(socket, true);
        reading = Task.Run(() => Read(stream));
    }

    /// <inheritdoc />
    public async ValueTask<JsonNode?> Call(string method, JsonObject? parameters = null, CancellationToken cancellation = default)
    {
        NetworkStream connection = stream ?? throw new InvalidOperationException("The client is not connected");
        long id = Interlocked.Increment(ref nextId);
        TaskCompletionSource<JsonObject> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = completion;
        try
        {
            ReadOnlyMemory<byte> line = wire.Encode(wire.Request(id, method, parameters));
            if (line.Length > limits.MaximumMessageBytes)
            {
                throw new IpcException(IpcErrorCode.InvalidRequest, $"The request is longer than {limits.MaximumMessageBytes} bytes", "ValueError");
            }

            await writeGate.WaitAsync(cancellation);
            try
            {
                await connection.WriteAsync(line, cancellation);
                await connection.FlushAsync(cancellation);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                throw new IpcException(IpcErrorCode.InternalError, $"The connection to the runtime was lost: {exception.Message}") { Transport = true };
            }
            finally
            {
                writeGate.Release();
            }

            JsonObject response = await completion.Task.WaitAsync(cancellation);
            return response["error"] is { } error ? throw wire.ToException(error) : response["result"]?.DeepClone();
        }
        finally
        {
            pending.TryRemove(id, out _);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await closing.CancelAsync();
        if (stream is not null)
        {
            await stream.DisposeAsync();
        }

        if (reading is not null)
        {
            await reading.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task Read(NetworkStream connection)
    {
        IIpcLineReader reader = new IpcLineReader(connection, limits.MaximumMessageBytes);
        try
        {
            while (!closing.IsCancellationRequested)
            {
                ReadOnlyMemory<byte>? line = await reader.Read(closing.Token);
                if (line is null)
                {
                    break;
                }

                JsonObject message = wire.ParseMessage(line.Value);
                if (message["id"] is { } id && id.GetValueKind() == JsonValueKind.Number)
                {
                    if (pending.TryGetValue(id.GetValue<long>(), out TaskCompletionSource<JsonObject>? completion))
                    {
                        completion.TrySetResult(message);
                    }
                }
                else if (message["method"]?.GetValueKind() == JsonValueKind.String)
                {
                    Notified?.Invoke(message["method"]!.GetValue<string>(), message["params"] as JsonObject ?? []);
                }
                else if (message["error"] is { } error)
                {
                    Fail(wire.ToException(error));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException or SocketException or IpcException)
        {
        }
        finally
        {
            Fail(new IpcException(IpcErrorCode.InternalError, "The runtime closed the connection") { Transport = true });
            closed.TrySetResult();
        }
    }

    private void Fail(IpcException failure)
    {
        foreach (TaskCompletionSource<JsonObject> completion in pending.Values)
        {
            completion.TrySetException(failure);
        }
    }
}
