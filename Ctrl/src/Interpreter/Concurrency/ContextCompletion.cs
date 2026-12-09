namespace Markwardt.ControlScript;

/// <summary>
/// A one-shot completion whose awaiter resumes through the synchronization context that was current when the completion was created.
/// Completing it posts to that context, so the awaiter always runs as its own slice and never inside the slice of the completer, and
/// nothing is left in flight between the completion call and the awaiter being queued.
/// </summary>
/// <typeparam name="TResult">The result type.</typeparam>
internal sealed class ContextCompletion<TResult>
{
    /// <summary>
    /// Creates a completion bound to the current synchronization context.
    /// </summary>
    public ContextCompletion()
        => source = new TaskCompletionSource<TResult>(context is null ? TaskCreationOptions.RunContinuationsAsynchronously : TaskCreationOptions.None);

    private readonly SynchronizationContext? context = SynchronizationContext.Current;

    private readonly TaskCompletionSource<TResult> source;

    /// <summary>
    /// Gets the task to await.
    /// </summary>
    public Task<TResult> Completion => source.Task;

    /// <summary>
    /// Completes successfully; later completions are ignored.
    /// </summary>
    /// <param name="result">The result.</param>
    public void SetResult(TResult result)
        => Deliver(() => source.TrySetResult(result));

    /// <summary>
    /// Completes with an error; later completions are ignored.
    /// </summary>
    /// <param name="exception">The error.</param>
    public void SetException(Exception exception)
        => Deliver(() => source.TrySetException(exception));

    /// <summary>
    /// Completes as cancelled; later completions are ignored.
    /// </summary>
    /// <param name="cancellation">The token that caused the cancellation.</param>
    public void SetCanceled(CancellationToken cancellation = default)
        => Deliver(() => source.TrySetCanceled(cancellation));

    private void Deliver(Action action)
    {
        if (context is null)
        {
            action();
            return;
        }

        context.Post(static state => ((Action)state!)(), action);
    }
}
