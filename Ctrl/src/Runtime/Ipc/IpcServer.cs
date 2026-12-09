#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Listens on the runtime's Unix socket and serves JSON-RPC requests from the method table.
/// </summary>
internal interface IIpcServer : IAsyncDisposable
{
    /// <summary>
    /// Gets the socket path while the server is listening.
    /// </summary>
    string? SocketPath { get; }

    /// <summary>
    /// Gets the number of open connections.
    /// </summary>
    int ConnectionCount { get; }

    /// <summary>
    /// Binds the socket with mode 0600 and starts accepting connections in the background.
    /// </summary>
    /// <param name="socketPath">The socket path.</param>
    /// <exception cref="InvalidOperationException">Another runtime already listens on the path.</exception>
    void Start(string socketPath);

    /// <summary>
    /// Stops accepting, closes every connection, waits for running requests and removes the socket file.
    /// </summary>
    /// <param name="cancellation">A token cancelling the wait.</param>
    /// <returns>A task that completes when the server has stopped.</returns>
    ValueTask Stop(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class IpcServer(IIpcMethodTable methods, IRemoteControlPolicy policy, IPeerCredentials credentials, IIpcWire wire, IpcLimits limits) : IIpcServer
{
    private readonly CancellationTokenSource stopping = new();
    private readonly ConcurrentDictionary<int, Task> connections = new();
    private Socket? listener;
    private Task? accepting;
    private int nextNumber;
    private int open;

    /// <inheritdoc />
    public string? SocketPath { get; private set; }

    /// <inheritdoc />
    public int ConnectionCount => Volatile.Read(ref open);

    /// <inheritdoc />
    public void Start(string socketPath)
    {
        if (listener is not null)
        {
            throw new InvalidOperationException("The server is already started");
        }

        RemoveStale(socketPath);
        Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Bind(new UnixDomainSocketEndPoint(socketPath));
            File.SetUnixFileMode(socketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            socket.Listen(limits.MaximumConnections);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        listener = socket;
        SocketPath = socketPath;
        accepting = Accept(socket);
    }

    /// <inheritdoc />
    public async ValueTask Stop(CancellationToken cancellation = default)
    {
        if (listener is null)
        {
            return;
        }

        await stopping.CancelAsync();
        listener.Dispose();
        listener = null;
        if (accepting is not null)
        {
            await accepting.WaitAsync(cancellation).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        await Task.WhenAll(connections.Values).WaitAsync(cancellation).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (SocketPath is not null && File.Exists(SocketPath))
        {
            File.Delete(SocketPath);
        }

        SocketPath = null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
        => await Stop();

    private void RemoveStale(string socketPath)
    {
        if (!File.Exists(socketPath))
        {
            return;
        }

        using Socket probe = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            probe.Connect(new UnixDomainSocketEndPoint(socketPath));
        }
        catch (SocketException)
        {
            File.Delete(socketPath);
            return;
        }

        throw new InvalidOperationException($"A runtime is already listening on {socketPath}");
    }

    private async Task Accept(Socket socket)
    {
        while (!stopping.IsCancellationRequested)
        {
            Socket client;
            try
            {
                client = await socket.AcceptAsync(stopping.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            int number = Interlocked.Increment(ref nextNumber);
            connections[number] = Task.Run(() => Serve(client, number));
        }
    }

    private async Task Serve(Socket client, int number)
    {
        try
        {
            if (credentials.PeerUser(client) != credentials.CurrentUser)
            {
                client.Dispose();
                return;
            }

            await using NetworkStream stream = new(client, true);
            using IpcSession session = new(number, stream, wire, stopping.Token);
            if (Interlocked.Increment(ref open) > limits.MaximumConnections)
            {
                Interlocked.Decrement(ref open);
                await session.Write(wire.Failure(null, new IpcException(IpcErrorCode.ApplicationError, $"The runtime serves at most {limits.MaximumConnections} connections", "ValueError")));
                return;
            }

            try
            {
                await Read(stream, session);
            }
            finally
            {
                Interlocked.Decrement(ref open);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or SocketException or OperationCanceledException)
        {
        }
        finally
        {
            connections.TryRemove(number, out _);
        }
    }

    private async Task Read(Stream stream, IpcSession session)
    {
        IIpcLineReader reader = new IpcLineReader(stream, limits.MaximumMessageBytes);
        List<Task> running = [];
        try
        {
            while (!session.Closed.IsCancellationRequested)
            {
                ReadOnlyMemory<byte>? line;
                try
                {
                    line = await reader.Read(session.Closed);
                }
                catch (IpcException failure)
                {
                    await session.Write(wire.Failure(null, failure));
                    return;
                }

                if (line is null)
                {
                    return;
                }

                running.RemoveAll(task => task.IsCompleted);
                running.Add(Dispatch(line.Value, session));
            }
        }
        finally
        {
            session.Dispose();
            await Task.WhenAll(running).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task Dispatch(ReadOnlyMemory<byte> line, IpcSession session)
    {
        IpcRequest request;
        try
        {
            request = wire.Parse(line);
        }
        catch (IpcException failure)
        {
            await session.Write(wire.Failure(null, failure));
            return;
        }

        JsonNode response;
        try
        {
            policy.Authorize(request);
            IpcHandler handler = methods.Find(request.Method) ?? throw new IpcException(IpcErrorCode.MethodNotFound, $"The method '{request.Method}' does not exist", "UnsupportedError");
            JsonNode? result = await handler(request, session, session.Closed);
            response = wire.Response(request.Id, result);
        }
        catch (OperationCanceledException) when (session.Closed.IsCancellationRequested)
        {
            return;
        }
        catch (IpcException failure)
        {
            response = wire.Failure(request.Id, failure);
        }
        catch (ScriptException failure)
        {
            response = wire.Failure(request.Id, new IpcException(IpcErrorCode.ApplicationError, failure.Message, failure.Error.Kind.Name));
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            response = wire.Failure(request.Id, new IpcException(IpcErrorCode.InternalError, failure.Message));
        }

        if (request.Id is not null)
        {
            await session.Write(response);
        }
    }
}
