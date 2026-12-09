namespace Markwardt.ControlScript;

/// <summary>
/// How a window ends, shared by the window and the ones a hot reload rebuilds in its place: the handles that refer to it and the tasks waiting for its result.
/// </summary>
internal interface IWindowCompletion
{
    /// <summary>
    /// Adds a handle that follows the window when it is rebuilt.
    /// </summary>
    /// <param name="handle">The handle.</param>
    void Add(WindowHandle handle);

    /// <summary>
    /// Points every handle at the window that now carries on.
    /// </summary>
    /// <param name="successor">The window.</param>
    void Retarget(IWindowInstance successor);

    /// <summary>
    /// Records the result and wakes every waiter. Only the first call counts.
    /// </summary>
    /// <param name="value">The result.</param>
    void Complete(ScriptValue value);

    /// <summary>
    /// Waits for the result; it is available at once when the window has closed. A waiter resumes through the scheduler it waited on, so the scheduler never looks settled between the close and the resumption.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ScriptException">A <c>CancelledError</c> when the wait is cancelled.</exception>
    ValueTask<ScriptValue> Wait(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class WindowCompletion : IWindowCompletion
{
    private readonly Lock gate = new();
    private readonly List<ContextCompletion<ScriptValue>> waiters = [];
    private readonly List<WindowHandle> handles = [];
    private ScriptValue? result;

    /// <inheritdoc />
    public void Add(WindowHandle handle)
    {
        lock (gate)
        {
            handles.Add(handle);
        }
    }

    /// <inheritdoc />
    public void Retarget(IWindowInstance successor)
    {
        lock (gate)
        {
            foreach (WindowHandle handle in handles)
            {
                handle.Window = successor;
            }
        }
    }

    /// <inheritdoc />
    public void Complete(ScriptValue value)
    {
        ContextCompletion<ScriptValue>[] waking;
        lock (gate)
        {
            if (result is not null)
            {
                return;
            }

            result = value;
            waking = [.. waiters];
            waiters.Clear();
        }

        foreach (ContextCompletion<ScriptValue> waiter in waking)
        {
            waiter.SetResult(value);
        }
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Wait(CancellationToken cancellation = default)
    {
        ContextCompletion<ScriptValue> waiter;
        lock (gate)
        {
            if (result is not null)
            {
                return result;
            }

            waiter = new ContextCompletion<ScriptValue>();
            waiters.Add(waiter);
        }

        using CancellationTokenRegistration registration = cancellation.Register(static item => ((ContextCompletion<ScriptValue>)item!).SetCanceled(), waiter);
        try
        {
            return await waiter.Completion;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            lock (gate)
            {
                waiters.Remove(waiter);
            }

            throw ScriptException.CancelledError("The wait for the window was cancelled");
        }
    }
}
