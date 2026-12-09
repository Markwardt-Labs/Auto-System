namespace Markwardt.ControlScript;

/// <summary>
/// The thread that owns the platform, the scene trees and rendering. Script code never runs on it; it receives plain updates.
/// </summary>
internal interface IUiThread
{
    /// <summary>
    /// Gets whether the calling thread is the UI thread.
    /// </summary>
    bool IsUiThread { get; }

    /// <summary>
    /// Queues work for the UI thread from any thread; it runs in order.
    /// </summary>
    /// <param name="work">The work.</param>
    void Post(Action work);

    /// <summary>
    /// Runs work on the UI thread and waits for it; inside the UI thread it runs at once.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the work has run.</returns>
    ValueTask Invoke(Action work, CancellationToken cancellation = default);

    /// <summary>
    /// Runs work on the UI thread and yields its result.
    /// </summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="work">The work.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The result.</returns>
    ValueTask<TResult> Invoke<TResult>(Func<TResult> work, CancellationToken cancellation = default);
}

/// <summary>
/// A UI thread for tests of code that has no host: work runs at once on the calling thread.
/// </summary>
internal sealed class InlineUiThread : IUiThread
{
    /// <inheritdoc />
    public bool IsUiThread => true;

    /// <inheritdoc />
    public void Post(Action work)
        => work();

    /// <inheritdoc />
    public ValueTask Invoke(Action work, CancellationToken cancellation = default)
    {
        work();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask<TResult> Invoke<TResult>(Func<TResult> work, CancellationToken cancellation = default)
        => ValueTask.FromResult(work());
}
