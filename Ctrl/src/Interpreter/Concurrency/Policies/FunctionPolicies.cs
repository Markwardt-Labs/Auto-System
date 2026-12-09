namespace Markwardt.ControlScript;

/// <summary>
/// Wraps functions in the behavior of the <c>@Exclusive</c>, <c>@Queued</c> and <c>@Debounced</c> annotations. Each wrapper holds the state of one function, so it is made once per function.
/// </summary>
internal interface IFunctionPolicies
{
    /// <summary>
    /// Wraps a function so calls made while one is running are ignored.
    /// </summary>
    /// <param name="inner">The function.</param>
    /// <returns>The wrapper.</returns>
    IScriptCallable Exclusive(IScriptCallable inner);

    /// <summary>
    /// Wraps a function so calls run one at a time in arrival order.
    /// </summary>
    /// <param name="inner">The function.</param>
    /// <returns>The wrapper.</returns>
    IScriptCallable Queued(IScriptCallable inner);

    /// <summary>
    /// Wraps a function so only the last call of a burst runs, after a quiet period.
    /// </summary>
    /// <param name="inner">The function.</param>
    /// <param name="delay">The quiet period.</param>
    /// <returns>The wrapper.</returns>
    IScriptCallable Debounced(IScriptCallable inner, TimeSpan delay);

    /// <summary>
    /// Wraps a function according to an annotation.
    /// </summary>
    /// <param name="inner">The function.</param>
    /// <param name="annotation">The annotation name without the at sign: <c>Exclusive</c>, <c>Queued</c> or <c>Debounced</c>.</param>
    /// <param name="arguments">The annotation arguments; <c>Debounced</c> takes a duration.</param>
    /// <returns>The wrapper, or <see langword="null" /> when the annotation is not a concurrency policy.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> when the arguments do not fit the annotation.</exception>
    IScriptCallable? Apply(IScriptCallable inner, string annotation, IReadOnlyList<ScriptValue> arguments);
}

/// <summary>
/// The default policies.
/// </summary>
/// <param name="scheduler">The scheduler that runs debounced calls.</param>
/// <param name="clock">The clock that measures debounce delays.</param>
internal sealed class FunctionPolicies(IInstanceScheduler scheduler, IClock clock) : IFunctionPolicies
{
    /// <inheritdoc />
    public IScriptCallable Exclusive(IScriptCallable inner)
        => new ExclusiveCallable(inner);

    /// <inheritdoc />
    public IScriptCallable Queued(IScriptCallable inner)
        => new QueuedCallable(inner);

    /// <inheritdoc />
    public IScriptCallable Debounced(IScriptCallable inner, TimeSpan delay)
        => new DebouncedCallable(inner, delay, clock, scheduler);

    /// <inheritdoc />
    public IScriptCallable? Apply(IScriptCallable inner, string annotation, IReadOnlyList<ScriptValue> arguments)
    {
        switch (annotation)
        {
            case "Exclusive":
                RequireNoArguments(annotation, arguments);
                return Exclusive(inner);
            case "Queued":
                RequireNoArguments(annotation, arguments);
                return Queued(inner);
            case "Debounced":
                if (arguments is not [DurationValue delay])
                {
                    throw ScriptException.TypeError("@Debounced takes one duration, such as @Debounced(300Milliseconds)");
                }

                return Debounced(inner, delay.ToTimeSpan());
            default:
                return null;
        }
    }

    private void RequireNoArguments(string annotation, IReadOnlyList<ScriptValue> arguments)
    {
        if (arguments.Count > 0)
        {
            throw ScriptException.TypeError($"@{annotation} takes no arguments");
        }
    }
}
