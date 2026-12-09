namespace Markwardt.ControlScript;

/// <summary>
/// Where instance logs go: <c>Print</c>, <c>Log.*</c> and errors, kept per instance and offered to attached viewers.
/// </summary>
internal interface ILogSink
{
    /// <summary>
    /// Appends an entry to its instance's log and announces it to subscribers.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the entry is written.</returns>
    ValueTask Write(LogEntry entry, CancellationToken cancellation = default);

    /// <summary>
    /// Calls a handler for every entry written from now on. Handlers run on the writer's thread and must not block.
    /// </summary>
    /// <param name="handler">The handler.</param>
    /// <returns>A disposable that unsubscribes.</returns>
    IDisposable Subscribe(Action<LogEntry> handler);

    /// <summary>
    /// Reads the newest entries of an instance's log.
    /// </summary>
    /// <param name="instance">The instance identifier.</param>
    /// <param name="count">The most entries to return.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The entries, oldest first.</returns>
    ValueTask<IReadOnlyList<LogEntry>> Read(string instance, int count, CancellationToken cancellation = default);
}
