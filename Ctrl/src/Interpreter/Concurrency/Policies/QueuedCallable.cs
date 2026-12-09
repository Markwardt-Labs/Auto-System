namespace Markwardt.ControlScript;

/// <summary>
/// <c>@Queued</c>: calls run one at a time in arrival order. A call waits for its turn in the calling task and yields its own result.
/// </summary>
/// <param name="inner">The wrapped function.</param>
internal sealed class QueuedCallable(IScriptCallable inner) : IScriptCallable
{
    private readonly object gate = new();
    private readonly List<ContextCompletion<bool>> waiting = [];
    private bool busy;

    /// <inheritdoc />
    public string Name => inner.Name;

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
    {
        await Enter(cancellation);
        try
        {
            return await inner.Invoke(arguments, cancellation);
        }
        finally
        {
            Leave();
        }
    }

    private async ValueTask Enter(CancellationToken cancellation = default)
    {
        ContextCompletion<bool> turn;
        lock (gate)
        {
            if (!busy)
            {
                busy = true;
                return;
            }

            turn = new ContextCompletion<bool>();
            waiting.Add(turn);
        }

        using CancellationTokenRegistration registration = cancellation.Register(
            () =>
            {
                lock (gate)
                {
                    if (!waiting.Remove(turn))
                    {
                        return;
                    }
                }

                turn.SetCanceled();
            });
        try
        {
            await turn.Completion;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            throw ScriptException.CancelledError("The queued call was cancelled");
        }
    }

    private void Leave()
    {
        ContextCompletion<bool> next;
        lock (gate)
        {
            if (waiting.Count == 0)
            {
                busy = false;
                return;
            }

            next = waiting[0];
            waiting.RemoveAt(0);
        }

        next.SetResult(true);
    }
}
