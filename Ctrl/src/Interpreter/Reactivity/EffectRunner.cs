namespace Markwardt.ControlScript;

/// <summary>
/// The runtime of one <c>effect</c>: runs once and again after a batch in which a dependency changed. A run is a task. Dependencies are the states read until the first
/// suspension point; the previous run is cancelled and its cleanups run before the next run starts, and disposing cancels the run and runs the cleanups.
/// </summary>
internal interface IEffectRunner : IDisposable
{
    /// <summary>
    /// Gets the effect name.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets how many times the body has been started.
    /// </summary>
    int RunCount { get; }
}

/// <summary>
/// The default effect runner.
/// </summary>
internal sealed class EffectRunner : IEffectRunner, IReactiveObserver, IScheduledWork
{
    /// <summary>
    /// Creates an effect and schedules its first run for the end of the current batch.
    /// </summary>
    /// <param name="context">The reactive context.</param>
    /// <param name="scheduler">The scheduler that runs the effect.</param>
    /// <param name="name">The effect name, or <see langword="null" /> for an anonymous one.</param>
    /// <param name="body">The effect body.</param>
    public EffectRunner(IReactiveContext context, IInstanceScheduler scheduler, string? name, Func<ValueTask> body)
    {
        this.context = context;
        this.scheduler = scheduler;
        this.body = body;
        Name = name ?? "effect";
        Order = context.NextOrder();
        context.Schedule(this);
    }

    private readonly IReactiveContext context;
    private readonly IInstanceScheduler scheduler;
    private readonly Func<ValueTask> body;
    private readonly DependencySet dependencies = new();
    private CleanupScope? scope;
    private TaskHandle? task;
    private bool started;
    private bool disposed;
    private int runCount;

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public long Order { get; }

    /// <inheritdoc />
    public bool IsBinding => false;

    /// <inheritdoc />
    public int RunCount => Volatile.Read(ref runCount);

    /// <inheritdoc />
    public IEnumerable<string> DependencyNames => dependencies.Sources.Select(source => source.Name);

    /// <inheritdoc />
    public void Invalidate()
        => context.Schedule(this);

    /// <inheritdoc />
    public void Run()
    {
        if (disposed || (started && !dependencies.HasChanged()))
        {
            return;
        }

        started = true;
        Interlocked.Increment(ref runCount);
        CleanupScope? previous = scope;
        TaskHandle? previousTask = task;
        if (previousTask is { IsCompleted: false })
        {
            previousTask.Cancel();
        }

        CleanupScope next = new();
        scope = next;
        task = scheduler.StartNow(_ => Cycle(previous, next), $"effect {Name}", detached: true);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!scheduler.IsInSlice)
        {
            scheduler.Post(Dispose);
            return;
        }

        if (disposed)
        {
            return;
        }

        disposed = true;
        dependencies.Unsubscribe(this);
        context.Unschedule(this);
        CleanupScope? last = scope;
        scope = null;
        task?.Cancel();
        task = null;
        if (last is not null)
        {
            scheduler.Start(
                async _ =>
                {
                    await last.Run(failure => scheduler.ReportFailure($"{Name} cleanup", failure));
                    return NullValue.Instance;
                },
                $"effect {Name} cleanup",
                detached: true);
        }
    }

    private async ValueTask<ScriptValue> Cycle(CleanupScope? previous, CleanupScope next)
    {
        if (previous is not null)
        {
            await previous.Run(failure => scheduler.ReportFailure($"{Name} cleanup", failure));
        }

        if (disposed)
        {
            return NullValue.Instance;
        }

        TrackingFrame frame = new(Name, false, true, next);
        ValueTask pending = default;
        Exception? failure = null;
        using (context.Enter(frame))
        {
            try
            {
                pending = body();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                frame.Close();
            }
        }

        ScriptException? cycle = Commit(frame);
        if (failure is not null)
        {
            throw failure;
        }

        await pending;
        return cycle is null ? NullValue.Instance : throw cycle;
    }

    private ScriptException? Commit(TrackingFrame frame)
    {
        if (disposed)
        {
            return null;
        }

        dependencies.Replace(frame.Reads, this);
        IReadOnlyList<string> moved = dependencies.Rebase();
        return moved.Count == 0 ? null : context.CycleError([.. moved.Prepend(Name)]);
    }
}
