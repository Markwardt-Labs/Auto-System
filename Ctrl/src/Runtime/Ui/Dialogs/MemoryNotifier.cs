namespace Markwardt.ControlScript;

/// <summary>
/// A notifier that only records what it was asked to show.
/// </summary>
internal sealed class MemoryNotifier : INotifier
{
    private readonly List<Notification> sent = [];
    private readonly object gate = new();

    /// <summary>
    /// Gets the notifications shown so far.
    /// </summary>
    public IReadOnlyList<Notification> Sent
    {
        get
        {
            lock (gate)
            {
                return [.. sent];
            }
        }
    }

    /// <inheritdoc />
    public bool IsSupported => true;

    /// <inheritdoc />
    public ValueTask Notify(Notification notification, CancellationToken cancellation = default)
    {
        lock (gate)
        {
            sent.Add(notification);
        }

        return ValueTask.CompletedTask;
    }
}
