namespace Markwardt.ControlScript;

/// <summary>
/// A queue of store changes that one consumer reads asynchronously.
/// </summary>
internal interface IStoreListener : IDisposable
{
    /// <summary>
    /// Waits for the next change.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The change, or <see langword="null" /> once the listener is disposed.</returns>
    ValueTask<StoreChangeEvent?> Next(CancellationToken cancellation = default);
}

/// <summary>
/// The default listener, a channel fed by a feed subscription.
/// </summary>
internal sealed class StoreListener : IStoreListener
{
    /// <summary>
    /// Starts listening.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <param name="prefix">The key prefix.</param>
    /// <param name="filter">Further limits the keys, or <see langword="null" />.</param>
    public StoreListener(IStoreChangeFeed feed, string prefix, Func<string, bool>? filter)
    {
        subscription = feed.Subscribe(prefix, change =>
        {
            if (filter is null || filter(change.Key))
            {
                channel.Writer.TryWrite(change);
            }
        });
    }

    private readonly Channel<StoreChangeEvent> channel = Channel.CreateUnbounded<StoreChangeEvent>();
    private readonly IDisposable subscription;

    /// <inheritdoc />
    public async ValueTask<StoreChangeEvent?> Next(CancellationToken cancellation = default)
    {
        while (await channel.Reader.WaitToReadAsync(cancellation))
        {
            if (channel.Reader.TryRead(out StoreChangeEvent? change))
            {
                return change;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        subscription.Dispose();
        channel.Writer.TryComplete();
    }
}
