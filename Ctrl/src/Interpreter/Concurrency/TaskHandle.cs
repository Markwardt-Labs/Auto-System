namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Task</c> handle: a script task that runs on an instance scheduler. State changes happen on the scheduler; reading and waiting are safe from any thread.
/// </summary>
/// <param name="scheduler">The scheduler that owns the task.</param>
/// <param name="name">The name shown in logs.</param>
/// <param name="parent">The task that started it, or <see langword="null" /> for a root task.</param>
internal sealed class TaskHandle(IInstanceScheduler scheduler, string name, TaskHandle? parent) : HandleValue
{
    private readonly object gate = new();
    private readonly CancellationTokenSource cancellationSource = new();
    private readonly List<ContextCompletion<bool>> waiters = [];
    private readonly List<Action<TaskHandle>> callbacks = [];
    private readonly List<TaskHandle> children = [];
    private TaskState state;
    private ScriptValue? result;
    private Exception? error;
    private bool observed;
    private bool cancelRequested;

    /// <inheritdoc />
    public override string TypeName => "Task";

    /// <summary>
    /// Gets the name shown in logs.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Gets the task that started this one, or <see langword="null" /> for a root task.
    /// </summary>
    public TaskHandle? Parent { get; } = parent;

    /// <summary>
    /// Gets the current state.
    /// </summary>
    public TaskState State
    {
        get
        {
            lock (gate)
            {
                return state;
            }
        }
    }

    /// <summary>
    /// Gets whether the task has finished in any way: success, failure or cancellation.
    /// </summary>
    public bool IsCompleted => State is TaskState.Succeeded or TaskState.Failed or TaskState.Cancelled;

    /// <summary>
    /// Gets whether cancellation was requested, which does not mean the task has stopped yet.
    /// </summary>
    public bool IsCancellationRequested
    {
        get
        {
            lock (gate)
            {
                return cancelRequested;
            }
        }
    }

    /// <summary>
    /// Gets whether something waited for the task or consumed its outcome, so a failure needs no separate log entry.
    /// </summary>
    public bool IsObserved
    {
        get
        {
            lock (gate)
            {
                return observed;
            }
        }
    }

    /// <summary>
    /// Gets the token that is cancelled when the task is cancelled.
    /// </summary>
    public CancellationToken Token => cancellationSource.Token;

    /// <summary>
    /// Gets the error of a failed task, or <see langword="null" />.
    /// </summary>
    public Exception? Error
    {
        get
        {
            lock (gate)
            {
                return error;
            }
        }
    }

    /// <summary>
    /// Gets the result of a task that succeeded. A failed task rethrows its error and a cancelled one throws <c>CancelledError</c>.
    /// </summary>
    /// <exception cref="ScriptException">The task has not finished (<c>ValueError</c>), failed, or was cancelled.</exception>
    public ScriptValue Result => IsCompleted ? GetResult() : throw ScriptException.ValueError($"The task '{Name}' has not finished");

    /// <summary>
    /// Cancels the task and every task it started; a task that has not started never runs.
    /// </summary>
    public void Cancel()
        => scheduler.Cancel(this);

    /// <summary>
    /// Waits for the task to finish and yields its result.
    /// </summary>
    /// <param name="cancellation">Cancels the wait, which does not cancel the task.</param>
    /// <returns>The result of the task.</returns>
    /// <exception cref="ScriptException">The task failed (its error) or was cancelled (<c>CancelledError</c>), the wait was cancelled, or a task waits for itself.</exception>
    public async ValueTask<ScriptValue> Wait(CancellationToken cancellation = default)
    {
        if (ReferenceEquals(scheduler.CurrentTask, this))
        {
            throw ScriptException.ValueError("A task cannot wait for itself");
        }

        await Finished(cancellation);
        return GetResult();
    }

    /// <summary>
    /// Waits for the task to finish without looking at its outcome.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the task has finished.</returns>
    /// <exception cref="ScriptException">The wait was cancelled (<c>CancelledError</c>).</exception>
    public async ValueTask Finished(CancellationToken cancellation = default)
    {
        ContextCompletion<bool>? waiter = null;
        lock (gate)
        {
            observed = true;
            if (!IsFinished())
            {
                waiter = new ContextCompletion<bool>();
                waiters.Add(waiter);
            }
        }

        if (waiter is null)
        {
            return;
        }

        using CancellationTokenRegistration registration = cancellation.Register(static item => ((ContextCompletion<bool>)item!).SetCanceled(), waiter);
        try
        {
            await waiter.Completion;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            lock (gate)
            {
                waiters.Remove(waiter);
            }

            throw ScriptException.CancelledError("The wait was cancelled");
        }
    }

    /// <summary>
    /// Gets the outcome of a finished task.
    /// </summary>
    /// <returns>The result.</returns>
    /// <exception cref="ScriptException">The task failed (its error) or was cancelled (<c>CancelledError</c>).</exception>
    public ScriptValue GetResult()
    {
        TaskState current;
        ScriptValue? value;
        Exception? failure;
        lock (gate)
        {
            current = state;
            value = result;
            failure = error;
        }

        return current switch
        {
            TaskState.Succeeded => value!,
            TaskState.Failed => throw failure!,
            TaskState.Cancelled => throw ScriptException.CancelledError($"The task '{Name}' was cancelled"),
            _ => throw ScriptException.ValueError($"The task '{Name}' has not finished"),
        };
    }

    /// <summary>
    /// Registers a callback that runs on the completing thread when the task finishes, or at once when it already has. The callback counts as consuming the outcome.
    /// </summary>
    /// <param name="callback">The callback; it must be quick and must not wait.</param>
    public void OnFinished(Action<TaskHandle> callback)
    {
        lock (gate)
        {
            observed = true;
            if (!IsFinished())
            {
                callbacks.Add(callback);
                return;
            }
        }

        callback(this);
    }

    /// <summary>
    /// Gets a snapshot of the tasks this task started that have not finished.
    /// </summary>
    /// <returns>The children.</returns>
    internal IReadOnlyList<TaskHandle> SnapshotChildren()
    {
        lock (gate)
        {
            return [.. children];
        }
    }

    /// <summary>
    /// Registers a started task as a child.
    /// </summary>
    /// <param name="child">The child.</param>
    internal void AttachChild(TaskHandle child)
    {
        lock (gate)
        {
            children.Add(child);
        }
    }

    /// <summary>
    /// Removes a finished child.
    /// </summary>
    /// <param name="child">The child.</param>
    internal void DetachChild(TaskHandle child)
    {
        lock (gate)
        {
            children.Remove(child);
        }
    }

    /// <summary>
    /// Moves a pending task to running.
    /// </summary>
    /// <returns>Whether the task was pending, so its body should run.</returns>
    internal bool MarkRunning()
    {
        lock (gate)
        {
            if (state != TaskState.Pending)
            {
                return false;
            }

            state = TaskState.Running;
            return true;
        }
    }

    /// <summary>
    /// Records a cancellation request.
    /// </summary>
    /// <returns>The state at the time of the request.</returns>
    internal TaskState MarkCancelRequested()
    {
        lock (gate)
        {
            cancelRequested = true;
            return state;
        }
    }

    /// <summary>
    /// Cancels the token, which wakes the suspended operations of the task.
    /// </summary>
    internal void SignalCancellation()
    {
        try
        {
            cancellationSource.Cancel();
        }
        catch (AggregateException)
        {
        }
    }

    /// <summary>
    /// Finishes the task; only the first call has an effect. The state changes at once but the waiters and callbacks are only woken by the returned action,
    /// so the caller can finish its own bookkeeping first.
    /// </summary>
    /// <param name="finalState">The final state.</param>
    /// <param name="value">The result of a successful task.</param>
    /// <param name="failure">The error of a failed task.</param>
    /// <returns>The action that wakes the waiters, or <see langword="null" /> when the task had already finished.</returns>
    internal Action? Complete(TaskState finalState, ScriptValue? value, Exception? failure)
    {
        ContextCompletion<bool>[] toWake;
        Action<TaskHandle>[] toCall;
        lock (gate)
        {
            if (IsFinished())
            {
                return null;
            }

            state = finalState;
            result = value;
            error = failure;
            toWake = [.. waiters];
            toCall = [.. callbacks];
            waiters.Clear();
            callbacks.Clear();
        }

        return () =>
        {
            foreach (Action<TaskHandle> callback in toCall)
            {
                callback(this);
            }

            foreach (ContextCompletion<bool> waiter in toWake)
            {
                waiter.SetResult(true);
            }
        };
    }

    private bool IsFinished()
        => state is TaskState.Succeeded or TaskState.Failed or TaskState.Cancelled;
}
