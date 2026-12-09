#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Finds the runtime socket, starts a runtime when none is listening, and says hello.
/// </summary>
internal interface IRuntimeConnector
{
    /// <summary>
    /// Connects to a running runtime without starting one.
    /// </summary>
    /// <param name="runtime">The runtime name.</param>
    /// <param name="cancellation">A token cancelling the connect.</param>
    /// <returns>A connected client after a successful <c>hello</c>, or null when nothing listens.</returns>
    /// <exception cref="RuntimeUnreachableException">The socket belongs to another user.</exception>
    /// <exception cref="IpcException">The protocol versions differ.</exception>
    ValueTask<IIpcClient?> TryConnect(string runtime, CancellationToken cancellation = default);

    /// <summary>
    /// Connects to the runtime, starting a detached one first when none is listening. Concurrent clients take the runtime lock, so exactly one runtime starts.
    /// </summary>
    /// <param name="runtime">The runtime name.</param>
    /// <param name="start">How to start the runtime.</param>
    /// <param name="cancellation">A token cancelling the connect.</param>
    /// <returns>A connected client.</returns>
    /// <exception cref="RuntimeUnreachableException">The runtime could not be started or did not come up.</exception>
    ValueTask<IIpcClient> Connect(string runtime, RuntimeStart start, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RuntimeConnector(IRuntimeLocations locations, IIpcClient.IFactory clients, IDaemonLauncher launcher, IpcLimits limits) : IRuntimeConnector
{
    private readonly TimeSpan startupTimeout = TimeSpan.FromSeconds(30);
    private readonly TimeSpan pollInterval = TimeSpan.FromMilliseconds(50);

    /// <inheritdoc />
    public async ValueTask<IIpcClient?> TryConnect(string runtime, CancellationToken cancellation = default)
    {
        string socket;
        try
        {
            socket = locations.SocketPath(runtime);
        }
        catch (InvalidOperationException exception)
        {
            throw new RuntimeUnreachableException(exception.Message);
        }

        if (!File.Exists(socket))
        {
            return null;
        }

        IIpcClient client = clients.Create();
        try
        {
            await client.Connect(socket, cancellation);
        }
        catch (IpcException failure) when (failure.Kind == "PermissionError")
        {
            await client.DisposeAsync();
            throw new RuntimeUnreachableException(failure.Message);
        }
        catch (IpcException)
        {
            await client.DisposeAsync();
            return null;
        }

        try
        {
            await client.Call("hello", new JsonObject { ["protocol"] = limits.ProtocolVersion }, cancellation);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }

        return client;
    }

    /// <inheritdoc />
    public async ValueTask<IIpcClient> Connect(string runtime, RuntimeStart start, CancellationToken cancellation = default)
    {
        if (await TryConnect(runtime, cancellation) is { } existing)
        {
            return existing;
        }

        string lockPath;
        try
        {
            lockPath = locations.LockPath(runtime);
        }
        catch (InvalidOperationException exception)
        {
            throw new RuntimeUnreachableException(exception.Message);
        }

        DateTime deadline = DateTime.UtcNow + startupTimeout;
        await using (FileStream gate = await Acquire(lockPath, deadline, cancellation))
        {
            if (await TryConnect(runtime, cancellation) is { } raced)
            {
                return raced;
            }

            launcher.Launch(runtime, start);
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(pollInterval, cancellation);
                if (await TryConnect(runtime, cancellation) is { } started)
                {
                    return started;
                }
            }
        }

        throw new RuntimeUnreachableException($"The runtime '{runtime}' did not start within {startupTimeout.TotalSeconds:0} seconds");
    }

    private async ValueTask<FileStream> Acquire(string lockPath, DateTime deadline, CancellationToken cancellation = default)
    {
        while (true)
        {
            try
            {
                return new FileStream(lockPath, new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(pollInterval, cancellation);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new RuntimeUnreachableException($"The runtime lock {lockPath} could not be taken: {exception.Message}");
            }
        }
    }
}
