namespace Markwardt.ControlScript;

/// <summary>
/// Sends calls to services and opens signal subscriptions; the seam between the script-level <c>Dbus</c> functions and the bus.
/// </summary>
internal interface IDbusTransport
{
    /// <summary>
    /// Calls a method.
    /// </summary>
    /// <param name="bus">The bus name, <c>Session</c> or <c>System</c>.</param>
    /// <param name="call">The call.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The reply values.</returns>
    /// <exception cref="DbusException">The bus or the service reported an error, or the bus is not reachable.</exception>
    ValueTask<IReadOnlyList<DbusValue>> Call(string bus, DbusCall call, CancellationToken cancellation = default);

    /// <summary>
    /// Subscribes to signals.
    /// </summary>
    /// <param name="bus">The bus name, <c>Session</c> or <c>System</c>.</param>
    /// <param name="match">The filter.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The subscription, which the caller disposes.</returns>
    /// <exception cref="DbusException">The bus is not reachable or refused the match rule.</exception>
    ValueTask<IDbusSubscription> Subscribe(string bus, DbusMatch match, CancellationToken cancellation = default);
}

/// <summary>
/// The default transport: one shared connection per bus for calls (reconnected when it drops) and one dedicated connection per subscription.
/// </summary>
/// <param name="connector">Opens connections.</param>
internal sealed class DbusTransport(IDbusConnector connector) : IDbusTransport, IAsyncDisposable
{
    private readonly Dictionary<string, IDbusConnection> shared = [];
    private readonly SemaphoreSlim gate = new(1, 1);

    private async ValueTask<IDbusConnection> Shared(string bus, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            if (shared.TryGetValue(bus, out IDbusConnection? existing) && existing.IsConnected)
            {
                return existing;
            }

            IDbusConnection created = await connector.Connect(bus, cancellation);
            shared[bus] = created;
            return created;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DbusValue>> Call(string bus, DbusCall call, CancellationToken cancellation = default)
    {
        IDbusConnection connection = await Shared(bus, cancellation);
        try
        {
            return (await connection.Call(call, cancellation)).Body;
        }
        catch (DbusException exception) when (exception.ErrorName == "org.freedesktop.DBus.Error.Disconnected" && !connection.IsConnected)
        {
            return (await (await Shared(bus, cancellation)).Call(call, cancellation)).Body;
        }
    }

    /// <inheritdoc />
    public async ValueTask<IDbusSubscription> Subscribe(string bus, DbusMatch match, CancellationToken cancellation = default)
    {
        IDbusConnection connection = await connector.Connect(bus, cancellation);
        DbusSubscription subscription = new(connection, match);
        try
        {
            await subscription.Start(cancellation);
            return subscription;
        }
        catch
        {
            await subscription.DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        List<IDbusConnection> open;
        await gate.WaitAsync();
        try
        {
            open = [.. shared.Values];
            shared.Clear();
        }
        finally
        {
            gate.Release();
        }

        foreach (IDbusConnection connection in open)
        {
            await connection.DisposeAsync();
        }
    }
}
