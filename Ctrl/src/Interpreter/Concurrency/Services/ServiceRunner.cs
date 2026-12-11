namespace Markwardt.ControlScript;

/// <summary>
/// The runtime of a <c>service</c> entity: a long-running task started with the instance and cancelled when it stops. A running service keeps the instance alive.
/// </summary>
internal interface IServiceRunner : IDisposable
{
    /// <summary>
    /// Gets the service name.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets whether the service is running, including while it waits to restart; a read inside a binding or effect is tracked.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gets how many times the service was restarted after a failure.
    /// </summary>
    int Restarts { get; }

    /// <summary>
    /// Starts the service; nothing happens when it is running.
    /// </summary>
    void Start();

    /// <summary>
    /// Cancels the service and waits for it to finish.
    /// </summary>
    /// <param name="cancellation">Stops waiting.</param>
    /// <returns>A task completing when the service has stopped.</returns>
    ValueTask Stop(CancellationToken cancellation = default);

    /// <summary>
    /// Creates services.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a service that is not yet running.
        /// </summary>
        /// <param name="options">The declaration.</param>
        /// <param name="body">The service body.</param>
        /// <returns>The service.</returns>
        IServiceRunner Create(ServiceOptions options, Func<CancellationToken, ValueTask> body);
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
        public IServiceRunner Create(ServiceOptions options, Func<CancellationToken, ValueTask> body)
            => new ServiceRunner(scheduler, clock, reactive, options, body);
    }
}

/// <summary>
/// The default service runner.
/// </summary>
internal sealed class ServiceRunner : IServiceRunner
{
    /// <summary>
    /// Creates a service that is not yet running.
    /// </summary>
    /// <param name="scheduler">The scheduler.</param>
    /// <param name="clock">The clock that measures the restart delay.</param>
    /// <param name="reactive">The reactive factory that backs <see cref="IsRunning"/>.</param>
    /// <param name="options">The declaration.</param>
    /// <param name="body">The service body.</param>
    public ServiceRunner(IInstanceScheduler scheduler, IClock clock, IReactiveFactory reactive, ServiceOptions options, Func<CancellationToken, ValueTask> body)
    {
        this.scheduler = scheduler;
        this.clock = clock;
        this.options = options;
        this.body = body;
        running = reactive.CreateState($"{options.Name}.IsRunning", ConditionValue.Of(false));
    }

    private readonly IInstanceScheduler scheduler;
    private readonly IClock clock;
    private readonly ServiceOptions options;
    private readonly Func<CancellationToken, ValueTask> body;
    private readonly IStateCell running;
    private TaskHandle? task;
    private IDisposable? activity;
    private int restarts;

    /// <inheritdoc />
    public string Name => options.Name;

    /// <inheritdoc />
    public bool IsRunning => running.Value is ConditionValue { Value: true };

    /// <inheritdoc />
    public int Restarts => Volatile.Read(ref restarts);

    /// <inheritdoc />
    public void Start()
    {
        if (!scheduler.IsInSlice)
        {
            scheduler.Post(Start);
            return;
        }

        if (IsRunning)
        {
            return;
        }

        running.Assign(ConditionValue.Of(true));
        activity = scheduler.KeepAlive($"service {options.Name}");
        TaskHandle started = scheduler.Start(Run, $"service {options.Name}", detached: true);
        task = started;
    }

    /// <inheritdoc />
    public async ValueTask Stop(CancellationToken cancellation = default)
    {
        TaskHandle? stopping = task;
        if (stopping is null)
        {
            return;
        }

        stopping.Cancel();
        await stopping.Finished(cancellation);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!scheduler.IsInSlice)
        {
            scheduler.Post(Dispose);
            return;
        }

        task?.Cancel();
    }

    private async ValueTask<ScriptValue> Run(CancellationToken cancellation = default)
    {
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                try
                {
                    await body(cancellation);
                    break;
                }
                catch (Exception exception) when (!cancellation.IsCancellationRequested)
                {
                    scheduler.ReportFailure($"service {options.Name}", exception);
                    if (!options.Restarts)
                    {
                        break;
                    }
                }

                await clock.Sleep(options.RestartDelay, cancellation);
                Interlocked.Increment(ref restarts);
            }
        }
        finally
        {
            running.Assign(ConditionValue.Of(false));
            task = null;
            Interlocked.Exchange(ref activity, null)?.Dispose();
        }

        return NullValue.Instance;
    }
}
