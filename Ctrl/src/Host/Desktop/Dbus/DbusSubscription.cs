namespace Markwardt.ControlScript;

/// <summary>
/// A live subscription to signals.
/// </summary>
internal interface IDbusSubscription : IAsyncDisposable
{
    /// <summary>
    /// Waits for the next signal that passes the filter.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The signal, or <see langword="null" /> when the subscription or the connection ended.</returns>
    ValueTask<DbusMessage?> Next(CancellationToken cancellation = default);
}

/// <summary>
/// A subscription on a dedicated connection, so the bus filters by the rule and nothing else arrives.
/// </summary>
/// <param name="connection">The dedicated connection.</param>
/// <param name="match">The filter.</param>
internal sealed class DbusSubscription(IDbusConnection connection, DbusMatch match) : IDbusSubscription
{
    /// <summary>
    /// Registers the match rule with the bus.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the bus accepted the rule.</returns>
    public async ValueTask Start(CancellationToken cancellation = default)
        => await connection.Call(new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = "AddMatch", Arguments = [DbusValue.String(match.Rule)] }, cancellation);

    /// <inheritdoc />
    public async ValueTask<DbusMessage?> Next(CancellationToken cancellation = default)
    {
        try
        {
            while (await connection.Signals.WaitToReadAsync(cancellation))
            {
                if (connection.Signals.TryRead(out DbusMessage? message) && match.Accepts(message))
                {
                    return message;
                }
            }
        }
        catch (ChannelClosedException)
        {
        }

        return null;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => connection.DisposeAsync();
}
