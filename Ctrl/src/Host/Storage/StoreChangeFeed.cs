namespace Markwardt.ControlScript;

/// <summary>
/// The in-process change feed of the data store, shared by every instance of a runtime so that a change made by one script reaches every other script watching it.
/// </summary>
internal interface IStoreChangeFeed
{
    /// <summary>
    /// Announces changes, in order, to every matching subscriber.
    /// </summary>
    /// <param name="changes">The changes.</param>
    void Publish(IReadOnlyList<StoreChangeEvent> changes);

    /// <summary>
    /// Calls a handler for every change whose key starts with a prefix. Handlers run on the publisher's thread and must not block.
    /// </summary>
    /// <param name="prefix">The key prefix, empty for everything.</param>
    /// <param name="handler">The handler.</param>
    /// <returns>A disposable that unsubscribes.</returns>
    IDisposable Subscribe(string prefix, Action<StoreChangeEvent> handler);

    /// <summary>
    /// Starts queueing the changes under a prefix for asynchronous reading.
    /// </summary>
    /// <param name="prefix">The key prefix, empty for everything.</param>
    /// <param name="filter">Further limits the keys, or <see langword="null" />.</param>
    /// <returns>The listener, which stops queueing when disposed.</returns>
    IStoreListener Listen(string prefix, Func<string, bool>? filter = null);
}

/// <summary>
/// The default feed.
/// </summary>
internal sealed class StoreChangeFeed : IStoreChangeFeed
{
    private readonly Lock gate = new();
    private List<Subscription> subscriptions = [];

    private void Remove(Subscription subscription)
    {
        lock (gate)
        {
            subscriptions = [.. subscriptions.Where(existing => !ReferenceEquals(existing, subscription))];
        }
    }

    /// <inheritdoc />
    public void Publish(IReadOnlyList<StoreChangeEvent> changes)
    {
        List<Subscription> snapshot;
        lock (gate)
        {
            snapshot = subscriptions;
        }

        foreach (StoreChangeEvent change in changes)
        {
            foreach (Subscription subscription in snapshot)
            {
                if (change.Key.StartsWith(subscription.Prefix, StringComparison.Ordinal))
                {
                    try
                    {
                        subscription.Handler(change);
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
                    {
                    }
                }
            }
        }
    }

    /// <inheritdoc />
    public IDisposable Subscribe(string prefix, Action<StoreChangeEvent> handler)
    {
        Subscription subscription = new(this, prefix, handler);
        lock (gate)
        {
            subscriptions = [.. subscriptions, subscription];
        }

        return subscription;
    }

    /// <inheritdoc />
    public IStoreListener Listen(string prefix, Func<string, bool>? filter = null)
        => new StoreListener(this, prefix, filter);

    private sealed class Subscription(StoreChangeFeed owner, string prefix, Action<StoreChangeEvent> handler) : IDisposable
    {
        public string Prefix { get; } = prefix;

        public Action<StoreChangeEvent> Handler { get; } = handler;

        public void Dispose()
            => owner.Remove(this);
    }
}
