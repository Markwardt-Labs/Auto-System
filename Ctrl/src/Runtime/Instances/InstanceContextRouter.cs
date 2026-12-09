namespace Markwardt.ControlScript;

/// <summary>
/// The context accessor of a runtime that hosts many instances. It finds the instance behind the current host call in two ways: the context a caller entered explicitly (UI events arrive on the UI thread, which has none), and otherwise the scheduler whose slice the call runs in, which every script task and binding of an instance does.
/// </summary>
internal interface IInstanceContextRouter : IInstanceContextAccessor
{
    /// <summary>
    /// Associates the slices of a scheduler with an instance context.
    /// </summary>
    /// <param name="scheduler">The scheduler of the instance.</param>
    /// <param name="context">The context of the instance.</param>
    /// <returns>The registration; disposing it removes the association.</returns>
    IDisposable Register(IInstanceScheduler scheduler, IInstanceContext context);
}

/// <inheritdoc />
internal sealed class InstanceContextRouter : IInstanceContextRouter
{
    private readonly AsyncLocal<IInstanceContext?> entered = new();
    private readonly ConcurrentDictionary<IInstanceScheduler, IInstanceContext> bySchedulers = new(ReferenceEqualityComparer.Instance);

    /// <inheritdoc />
    public IInstanceContext Current => entered.Value
        ?? (SynchronizationContext.Current is SchedulerContext context && bySchedulers.TryGetValue(context.Scheduler, out IInstanceContext? found) ? found : null)
        ?? throw new InvalidOperationException("No instance is running on this call");

    /// <inheritdoc />
    public IDisposable Enter(IInstanceContext context)
    {
        IInstanceContext? previous = entered.Value;
        entered.Value = context;
        return new ActionDisposable(() => entered.Value = previous);
    }

    /// <inheritdoc />
    public IDisposable Register(IInstanceScheduler scheduler, IInstanceContext context)
    {
        bySchedulers[scheduler] = context;
        return new ActionDisposable(() => bySchedulers.TryRemove(scheduler, out _));
    }
}
