namespace Markwardt.ControlScript;

/// <summary>
/// A queue that an event source fills and a script stream drains, so a callback of the core library becomes items a <c>for</c> loop can wait for.
/// </summary>
/// <typeparam name="TItem">The item type.</typeparam>
internal interface IEventFeed<TItem> : IAsyncDisposable
    where TItem : class
{
    /// <summary>
    /// Adds an item; nothing happens once the feed is disposed.
    /// </summary>
    /// <param name="item">The item.</param>
    void Push(TItem item);

    /// <summary>
    /// Waits for the next item.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The item, or <see langword="null" /> once the feed is disposed and drained.</returns>
    ValueTask<TItem?> Next(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="detach">Stops the source from feeding this queue, or <see langword="null" />.</param>
/// <param name="coalesce">Whether a pending item makes further items redundant, as for change signals the consumer answers by reading the current state.</param>
internal sealed class EventFeed<TItem>(Action? detach = null, bool coalesce = false) : IEventFeed<TItem>
    where TItem : class
{
    private readonly Channel<TItem> channel = coalesce ? Channel.CreateBounded<TItem>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite }) : Channel.CreateUnbounded<TItem>();
    private int disposed;

    /// <inheritdoc />
    public void Push(TItem item)
        => channel.Writer.TryWrite(item);

    /// <inheritdoc />
    public async ValueTask<TItem?> Next(CancellationToken cancellation = default)
        => await channel.Reader.WaitToReadAsync(cancellation) && channel.Reader.TryRead(out TItem? item) ? item : null;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            detach?.Invoke();
            channel.Writer.TryComplete();
        }

        return ValueTask.CompletedTask;
    }
}
