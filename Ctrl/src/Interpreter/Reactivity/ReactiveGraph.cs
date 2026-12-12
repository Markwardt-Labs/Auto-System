namespace Markwardt.ControlScript;

/// <summary>
/// The reactive graph of one instance: creates states, derived values, effects and bindings, tracks dependencies across async code, and batches updates to the end of each task slice.
/// Cells and the graph belong to the instance's scheduler: use them from a slice (<see cref="IInstanceScheduler.Run(Action, CancellationToken)"/> from other threads).
/// </summary>
internal interface IReactiveGraph : IReactiveFactory, IDisposable
{
    /// <summary>
    /// Gets whether the calling code runs inside a binding or derive, where assigning state, starting a task and suspending are errors.
    /// </summary>
    bool IsPure { get; }

    /// <summary>
    /// Creates a state cell that the host layer can observe and restore, for <c>persisted</c>, <c>shared</c> and <c>secret</c> states.
    /// </summary>
    /// <param name="name">The state name.</param>
    /// <param name="initial">The initial value.</param>
    /// <returns>The cell.</returns>
    IObservableStateCell CreateObservableState(string name, ScriptValue initial);

    /// <summary>
    /// Creates a node-property binding. It is evaluated once now; afterwards <paramref name="apply"/> runs after each batch in which the value changed.
    /// </summary>
    /// <param name="name">The binding name.</param>
    /// <param name="compute">The pure expression.</param>
    /// <param name="apply">Receives each new value.</param>
    /// <param name="failed">Receives the error when a re-evaluation throws.</param>
    /// <returns>The binding; dispose it with the node.</returns>
    IBinding CreateBinding(string name, Func<ScriptValue> compute, Action<ScriptValue> apply, Action<Exception>? failed = null);

    /// <summary>
    /// Throws <c>ValueError</c> when called inside a binding or derive. Suspending functions call it before they suspend.
    /// </summary>
    /// <param name="operation">The operation, for the message.</param>
    void EnsureMaySuspend(string operation);

    /// <summary>
    /// Throws <c>ValueError</c> when called inside a binding or derive. Operations with effects, such as starting a task, call it first.
    /// </summary>
    /// <param name="operation">The operation, for the message.</param>
    void EnsureMayMutate(string operation);

    /// <summary>
    /// Runs the queued effects and binding updates. The scheduler's slice-end hook calls it, so it only needs calling directly in a slice that wants updates earlier.
    /// </summary>
    void Flush();

    /// <summary>
    /// Creates graphs.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a graph that batches on a scheduler.
        /// </summary>
        /// <param name="scheduler">The scheduler of the instance.</param>
        /// <returns>The graph.</returns>
        IReactiveGraph Create(IInstanceScheduler scheduler);
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IReactiveGraph Create(IInstanceScheduler scheduler)
            => new ReactiveGraph(scheduler);
    }
}

/// <summary>
/// The default graph.
/// </summary>
internal sealed class ReactiveGraph : IReactiveGraph, IReactiveContext
{
    /// <summary>
    /// Creates a graph and hooks it to the end of every slice of the scheduler.
    /// </summary>
    /// <param name="scheduler">The scheduler of the instance.</param>
    public ReactiveGraph(IInstanceScheduler scheduler)
    {
        this.scheduler = scheduler;
        containers = new ContainerTracker();
        scheduler.SliceEnded += OnSliceEnded;
    }

    private readonly IInstanceScheduler scheduler;
    private readonly ContainerTracker containers;
    private readonly AsyncLocal<TrackingFrame?> frame = new();
    private readonly HashSet<IScheduledWork> pending = [];
    private readonly List<IReactiveSource> computing = [];
    private readonly int maximumRounds = 100;
    private long version;
    private long order;
    private bool flushing;
    private bool flushPosted;

    /// <inheritdoc />
    public bool IsPure => frame.Value is { IsPure: true };

    /// <inheritdoc />
    long IReactiveContext.Version => version;

    /// <inheritdoc />
    public IContainerTracker Containers => containers;

    /// <inheritdoc />
    public IStateCell CreateState(string name, ScriptValue initial)
        => new StateCell(this, name, initial);

    /// <inheritdoc />
    public IObservableStateCell CreateObservableState(string name, ScriptValue initial)
        => new StateCell(this, name, initial);

    /// <inheritdoc />
    public IDerivedCell CreateDerived(string name, Func<ScriptValue> compute)
        => new DerivedCell(this, name, () => Slot.From(compute()));

    /// <inheritdoc />
    public IDerivedCell CreateDerivedSlot(string name, Func<Slot> compute)
        => new DerivedCell(this, name, compute);

    /// <inheritdoc />
    public IDisposable CreateEffect(string? name, Func<ValueTask> body)
        => new EffectRunner(this, scheduler, name, body);

    /// <inheritdoc />
    public IBinding CreateBinding(string name, Func<ScriptValue> compute, Action<ScriptValue> apply, Action<Exception>? failed = null)
        => new Binding(this, name, compute, apply, failed);

    /// <inheritdoc />
    public ScriptValue Untrack(Func<ScriptValue> action)
    {
        TrackingFrame? current = frame.Value;
        using (Enter(new TrackingFrame(current?.Name, current?.IsPure ?? false, false, current?.Owner)))
        {
            return action();
        }
    }

    /// <inheritdoc />
    public void OnCleanup(Func<ValueTask> cleanup)
    {
        ICleanupScope owner = frame.Value?.Owner ?? throw ScriptException.ValueError("OnCleanup can only be called inside an effect");
        owner.AddCleanup(cleanup);
    }

    /// <inheritdoc />
    public void EnsureMaySuspend(string operation)
    {
        if (IsPure)
        {
            throw ScriptException.ValueError($"{operation} suspends and cannot be called inside a binding or derive");
        }
    }

    /// <inheritdoc />
    public void EnsureMayMutate(string operation)
    {
        if (IsPure)
        {
            throw ScriptException.ValueError($"{operation} cannot be called inside a binding or derive");
        }
    }

    /// <inheritdoc />
    public void Flush()
    {
        if (flushing)
        {
            return;
        }

        flushing = true;
        flushPosted = false;
        try
        {
            containers.Sync();
            int rounds = 0;
            while (pending.Count > 0)
            {
                if (++rounds > maximumRounds)
                {
                    ReportRunaway();
                    pending.Clear();
                    break;
                }

                IScheduledWork[] batch = [.. pending.OrderBy(work => work.IsBinding ? 0 : 1).ThenBy(work => work.Order)];
                pending.Clear();
                foreach (IScheduledWork work in batch)
                {
                    try
                    {
                        work.Run();
                    }
                    catch (Exception exception)
                    {
                        scheduler.ReportFailure(work.Name, exception);
                    }

                    containers.Sync();
                }
            }
        }
        finally
        {
            flushing = false;
        }
    }

    /// <inheritdoc />
    public void Dispose()
        => scheduler.SliceEnded -= OnSliceEnded;

    /// <inheritdoc />
    public void RecordRead(IReactiveSource source)
    {
        TrackingFrame? current = frame.Value;
        current?.Record(source);
    }

    /// <inheritdoc />
    public void NoteChange()
        => version++;

    /// <inheritdoc />
    public ScriptException? Validate(IReactiveSource source)
    {
        TrackingFrame? current = frame.Value;
        if (current is null)
        {
            return null;
        }

        if (current.IsPure)
        {
            return ScriptException.ValueError($"'{source.Name}' cannot be changed inside a binding or derive ('{current.Name}')");
        }

        return current.IsRecording && current.Reads.ContainsKey(source) ? CycleError([current.Name ?? "effect", source.Name]) : null;
    }

    /// <inheritdoc />
    public ScriptException CycleError(IReadOnlyList<string> names)
        => ScriptException.CycleError($"Cycle detected: {string.Join(" -> ", names)}", ListValue.Of(names.Select(name => (ScriptValue)new TextValue(name))));

    /// <inheritdoc />
    public IDisposable BeginCompute(IReactiveSource source)
    {
        int index = computing.IndexOf(source);
        if (index >= 0)
        {
            throw CycleError([.. computing.Skip(index).Select(item => item.Name).Append(source.Name)]);
        }

        computing.Add(source);
        return new ActionDisposable(() => computing.Remove(source));
    }

    /// <inheritdoc />
    public IDisposable Enter(TrackingFrame next)
    {
        TrackingFrame? previous = frame.Value;
        frame.Value = next;
        return new ActionDisposable(() => frame.Value = previous);
    }

    /// <inheritdoc />
    public long NextOrder()
        => Interlocked.Increment(ref order);

    /// <inheritdoc />
    public void Schedule(IScheduledWork work)
    {
        if (!pending.Add(work) || flushing || scheduler.IsInSlice || flushPosted)
        {
            return;
        }

        flushPosted = true;
        scheduler.Post(Flush);
    }

    /// <inheritdoc />
    public void Unschedule(IScheduledWork work)
        => pending.Remove(work);

    private void OnSliceEnded()
    {
        if (pending.Count > 0)
        {
            Flush();
        }
    }

    private void ReportRunaway()
    {
        List<string> names = [];
        foreach (IScheduledWork work in pending)
        {
            names.Add(work.Name);
            names.AddRange(work.DependencyNames);
        }

        scheduler.ReportFailure("reactive graph", CycleError([.. names.Distinct()]));
    }
}
