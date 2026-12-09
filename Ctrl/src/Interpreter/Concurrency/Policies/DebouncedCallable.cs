namespace Markwardt.ControlScript;

/// <summary>
/// <c>@Debounced(delay)</c>: a call waits until the delay has passed with no further call, each new call replaces the waiting one, and calls return <c>null</c> at once.
/// The delayed call runs as its own root task, so it is not tied to the task that made the call.
/// </summary>
/// <param name="inner">The wrapped function.</param>
/// <param name="delay">The quiet period.</param>
/// <param name="clock">The clock that measures the quiet period.</param>
/// <param name="scheduler">The scheduler that runs the delayed call.</param>
internal sealed class DebouncedCallable(IScriptCallable inner, TimeSpan delay, IClock clock, IInstanceScheduler scheduler) : IScriptCallable
{
    /// <summary>
    /// A call waiting out the quiet period.
    /// </summary>
    private sealed class PendingCall
    {
        /// <summary>
        /// Gets or sets the task that waits and then runs the call.
        /// </summary>
        public TaskHandle? Task { get; set; }

        /// <summary>
        /// Gets or sets whether the quiet period is over and the call is running, so a newer call no longer replaces it.
        /// </summary>
        public bool IsExecuting { get; set; }

        /// <summary>
        /// Gets the monotonic time of the call.
        /// </summary>
        public TimeSpan CalledAt { get; init; }
    }

    private readonly object gate = new();
    private PendingCall? pending;

    /// <inheritdoc />
    public string Name => inner.Name;

    /// <inheritdoc />
    public ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
    {
        PendingCall call = new() { CalledAt = clock.Monotonic };
        lock (gate)
        {
            if (pending is { IsExecuting: false, Task: not null })
            {
                pending.Task.Cancel();
            }

            pending = call;
            call.Task = scheduler.Start(token => Run(call, arguments, token), $"debounced {inner.Name}", detached: true);
        }

        return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
    }

    private async ValueTask<ScriptValue> Run(PendingCall call, CallArguments arguments, CancellationToken cancellation = default)
    {
        await clock.Sleep(delay - (clock.Monotonic - call.CalledAt), cancellation);
        lock (gate)
        {
            call.IsExecuting = true;
            if (ReferenceEquals(pending, call))
            {
                pending = null;
            }
        }

        return await inner.Invoke(arguments, cancellation);
    }
}
