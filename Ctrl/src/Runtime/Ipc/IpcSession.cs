namespace Markwardt.ControlScript;

/// <summary>
/// One client connection as the handlers see it.
/// </summary>
internal interface IIpcSession
{
    /// <summary>
    /// Gets the connection number.
    /// </summary>
    int Number { get; }

    /// <summary>
    /// Gets a token cancelled when the connection closes.
    /// </summary>
    CancellationToken Closed { get; }

    /// <summary>
    /// Sends a notification to the client.
    /// </summary>
    /// <param name="method">The notification method.</param>
    /// <param name="parameters">The notification parameters.</param>
    /// <param name="cancellation">A token cancelling the send.</param>
    /// <returns>A task that completes when the line was written.</returns>
    ValueTask Notify(string method, JsonNode? parameters, CancellationToken cancellation = default);

    /// <summary>
    /// Registers a resource that is disposed when the connection closes.
    /// </summary>
    /// <param name="resource">The resource.</param>
    void Track(IDisposable resource);
}

/// <inheritdoc />
internal sealed class IpcSession(int number, Stream stream, IIpcWire wire, CancellationToken cancellation = default) : IIpcSession, IDisposable
{
    private readonly SemaphoreSlim writeGate = new(1, 1);
    private readonly CancellationTokenSource closed = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
    private readonly List<IDisposable> resources = [];
    private readonly Lock resourcesGate = new();
    private bool disposed;

    /// <inheritdoc />
    public int Number { get; } = number;

    /// <inheritdoc />
    public CancellationToken Closed => closed.Token;

    /// <inheritdoc />
    public ValueTask Notify(string method, JsonNode? parameters, CancellationToken cancellation = default)
        => Write(wire.Notification(method, parameters), cancellation);

    /// <inheritdoc />
    public void Track(IDisposable resource)
    {
        lock (resourcesGate)
        {
            if (!disposed)
            {
                resources.Add(resource);
                return;
            }
        }

        resource.Dispose();
    }

    /// <summary>
    /// Writes one message to the client, serialized with every other write.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellation">A token cancelling the write.</param>
    /// <returns>A task that completes when the line was written.</returns>
    public async ValueTask Write(JsonNode message, CancellationToken cancellation = default)
    {
        ReadOnlyMemory<byte> line = wire.Encode(message);
        await writeGate.WaitAsync(cancellation);
        try
        {
            if (!closed.IsCancellationRequested)
            {
                await stream.WriteAsync(line, cancellation);
                await stream.FlushAsync(cancellation);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or SocketException)
        {
            await closed.CancelAsync();
        }
        finally
        {
            writeGate.Release();
        }
    }

    /// <summary>
    /// Closes the session: cancels its token and disposes everything it tracked.
    /// </summary>
    public void Dispose()
    {
        List<IDisposable> toDispose;
        lock (resourcesGate)
        {
            disposed = true;
            toDispose = [.. resources];
            resources.Clear();
        }

        closed.Cancel();
        foreach (IDisposable resource in toDispose)
        {
            resource.Dispose();
        }
    }
}
