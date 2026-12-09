namespace Markwardt.ControlScript;

/// <summary>
/// Collects tasks as they finish, so a combinator can react to them in completion order.
/// </summary>
internal interface ITaskWatcher
{
    /// <summary>
    /// Starts watching a task. A failure of a watched task is considered consumed by the watcher.
    /// </summary>
    /// <param name="task">The task.</param>
    void Watch(TaskHandle task);

    /// <summary>
    /// Waits for the next watched task to finish.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The task that finished.</returns>
    /// <exception cref="ScriptException"><c>CancelledError</c> when the wait is cancelled.</exception>
    ValueTask<TaskHandle> Next(CancellationToken cancellation = default);
}

/// <summary>
/// The default watcher. One consumer may call <see cref="Next(CancellationToken)"/> at a time.
/// </summary>
internal sealed class TaskWatcher : ITaskWatcher
{
    private readonly object gate = new();
    private readonly Queue<TaskHandle> finished = new();
    private ContextCompletion<bool>? waiter;

    /// <inheritdoc />
    public void Watch(TaskHandle task)
        => task.OnFinished(OnFinished);

    /// <inheritdoc />
    public async ValueTask<TaskHandle> Next(CancellationToken cancellation = default)
    {
        while (true)
        {
            ContextCompletion<bool> pending;
            lock (gate)
            {
                if (finished.TryDequeue(out TaskHandle? task))
                {
                    return task;
                }

                pending = new ContextCompletion<bool>();
                waiter = pending;
            }

            using CancellationTokenRegistration registration = cancellation.Register(static item => ((ContextCompletion<bool>)item!).SetCanceled(), pending);
            try
            {
                await pending.Completion;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                lock (gate)
                {
                    waiter = null;
                }

                throw ScriptException.CancelledError("The wait was cancelled");
            }
        }
    }

    private void OnFinished(TaskHandle task)
    {
        ContextCompletion<bool>? toWake;
        lock (gate)
        {
            finished.Enqueue(task);
            toWake = waiter;
            waiter = null;
        }

        toWake?.SetResult(true);
    }
}
