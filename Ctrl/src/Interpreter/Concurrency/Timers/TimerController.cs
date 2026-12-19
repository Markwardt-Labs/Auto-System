namespace Markwardt.ControlScript;

/// <summary>
/// The runtime of a <c>timer</c> entity: <c>every</c> repeats, <c>after</c> fires once, ticks are tasks, and a tick that is still running when the next is due is skipped, not queued.
/// A running timer keeps the instance alive. Members must be used on the scheduler (the methods post themselves when called from another thread).
/// </summary>
internal interface ITimerController : IDisposable
{
    /// <summary>
    /// Gets the timer name.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets whether the timer is running; a read inside a binding or effect is tracked.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gets how many ticks were skipped because the previous one was still running.
    /// </summary>
    int SkippedTicks { get; }

    /// <summary>
    /// Starts the timer unless it is paused, as the instance does when it starts.
    /// </summary>
    void Launch();

    /// <summary>
    /// Starts the timer; nothing happens when it is running.
    /// </summary>
    void Start();

    /// <summary>
    /// Stops the timer; a tick already running continues, but no new tick starts from the moment of the call, even while the stop waits its turn behind a busy slice. Nothing happens when it is stopped.
    /// </summary>
    void Stop();

    /// <summary>
    /// Creates timers.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a timer that is not yet running.
        /// </summary>
        /// <param name="options">The declaration.</param>
        /// <param name="tick">The tick handler.</param>
        /// <returns>The timer.</returns>
        ITimerController Create(TimerOptions options, Func<CancellationToken, ValueTask> tick);
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    /// <param name="scheduler">The scheduler.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="reactive">The reactive factory that backs <see cref="IsRunning"/>.</param>
    sealed class Factory(IInstanceScheduler scheduler, IClock clock, IReactiveFactory reactive) : IFactory
    {
        /// <inheritdoc />
        public ITimerController Create(TimerOptions options, Func<CancellationToken, ValueTask> tick)
            => new TimerController(scheduler, clock, reactive, options, tick);
    }
}

/// <summary>
/// The default timer.
/// </summary>
internal sealed class TimerController : ITimerController
{
    /// <summary>
    /// Creates a timer that is not yet running.
    /// </summary>
    /// <param name="scheduler">The scheduler.</param>
    /// <param name="clock">The clock that measures the interval.</param>
    /// <param name="reactive">The reactive factory that backs <see cref="IsRunning"/>.</param>
    /// <param name="options">The declaration.</param>
    /// <param name="tick">The tick handler.</param>
    public TimerController(IInstanceScheduler scheduler, IClock clock, IReactiveFactory reactive, TimerOptions options, Func<CancellationToken, ValueTask> tick)
    {
        if (options.Interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "A timer interval must be positive");
        }

        this.scheduler = scheduler;
        this.clock = clock;
        this.options = options;
        this.tick = tick;
        running = reactive.CreateState($"{options.Name}.IsRunning", ConditionValue.Of(false));
    }

    private readonly IInstanceScheduler scheduler;
    private readonly IClock clock;
    private readonly TimerOptions options;
    private readonly Func<CancellationToken, ValueTask> tick;
    private readonly IStateCell running;
    private TaskHandle? loop;
    private TaskHandle? current;
    private IDisposable? activity;
    private int skipped;
    private bool disposed;
    private bool halting;

    /// <inheritdoc />
    public string Name => options.Name;

    /// <inheritdoc />
    public bool IsRunning => running.Value is ConditionValue { Value: true };

    /// <inheritdoc />
    public int SkippedTicks => Volatile.Read(ref skipped);

    /// <inheritdoc />
    public void Launch()
    {
        if (!options.Paused)
        {
            Start();
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        if (!scheduler.IsInSlice)
        {
            scheduler.Post(Start);
            return;
        }

        if (disposed || IsRunning)
        {
            return;
        }

        Volatile.Write(ref halting, false);
        running.Assign(ConditionValue.Of(true));
        activity = scheduler.KeepAlive($"timer {options.Name}");
        loop = scheduler.Start(Loop, $"timer {options.Name}", detached: true);
    }

    /// <inheritdoc />
    public void Stop()
    {
        Volatile.Write(ref halting, true);
        if (!scheduler.IsInSlice)
        {
            scheduler.Post(Stop);
            return;
        }

        if (!IsRunning)
        {
            return;
        }

        Halt();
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
        if (IsRunning)
        {
            Halt();
        }

        current?.Cancel();
    }

    private void Halt()
    {
        running.Assign(ConditionValue.Of(false));
        loop?.Cancel();
        loop = null;
        Interlocked.Exchange(ref activity, null)?.Dispose();
    }

    private async ValueTask<ScriptValue> Loop(CancellationToken cancellation = default)
    {
        do
        {
            await clock.Sleep(options.Interval, cancellation);
            cancellation.ThrowIfCancellationRequested();
            Fire();
        }
        while (options.Repeats);

        running.Assign(ConditionValue.Of(false));
        loop = null;
        Interlocked.Exchange(ref activity, null)?.Dispose();
        return NullValue.Instance;
    }

    private void Fire()
    {
        if (Volatile.Read(ref halting))
        {
            return;
        }

        if (current is { IsCompleted: false })
        {
            Interlocked.Increment(ref skipped);
            return;
        }

        current = scheduler.Start(
            async token =>
            {
                await tick(token);
                return NullValue.Instance;
            },
            $"timer {options.Name} tick",
            detached: true);
    }
}
