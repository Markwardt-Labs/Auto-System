namespace Markwardt.ControlScript;

/// <summary>
/// The cooperative scheduler of one instance. All script code of the instance runs on it, one slice at a time, and tasks interleave only at suspension points.
/// </summary>
internal interface IInstanceScheduler : ISettlement, IExecutionInterrupt, IAsyncDisposable
{
    /// <summary>
    /// Raised after every task slice, before the next one starts, on the scheduler; batching of reactive writes hangs on it.
    /// </summary>
    event Action? SliceEnded;

    /// <summary>
    /// Raised when the instance becomes idle: no live tasks, no activities and no queued work.
    /// </summary>
    event Action? Idled;

    /// <summary>
    /// Raised for failures the runtime should log: tasks that failed unobserved, and errors reported with <see cref="ReportFailure(string, Exception)"/>.
    /// </summary>
    event Action<TaskFailure>? Failed;

    /// <summary>
    /// Gets whether the calling thread is running a slice of this scheduler.
    /// </summary>
    bool IsInSlice { get; }

    /// <summary>
    /// Gets whether there are no live tasks, no activities and no queued work.
    /// </summary>
    bool IsIdle { get; }

    /// <summary>
    /// Gets whether <see cref="Shutdown(TimeSpan?, CancellationToken)"/> has begun; tasks started after that are cancelled at once.
    /// </summary>
    bool IsShuttingDown { get; }

    /// <summary>
    /// Gets the number of tasks that have not finished.
    /// </summary>
    int LiveTaskCount { get; }

    /// <summary>
    /// Gets the number of open activities, such as running timers, that keep the instance alive.
    /// </summary>
    int ActivityCount { get; }

    /// <summary>
    /// Gets the task the calling code runs in, or <see langword="null" /> outside a task. It flows across awaits.
    /// </summary>
    TaskHandle? CurrentTask { get; }

    /// <summary>
    /// Gets the cancellation token of <see cref="CurrentTask"/>, or <see cref="CancellationToken.None"/> outside a task.
    /// </summary>
    CancellationToken CurrentToken { get; }

    /// <summary>
    /// Gets the synchronization context whose posts run on this scheduler.
    /// </summary>
    SynchronizationContext Context { get; }

    /// <summary>
    /// Starts a task. Its first slice runs after the current one ends, never inside it.
    /// </summary>
    /// <param name="body">The task body; it receives the task's token.</param>
    /// <param name="name">The name shown in logs.</param>
    /// <param name="detached">Whether the task is a root task instead of a child of the current task, so cancelling the current task leaves it alone.</param>
    /// <returns>The handle.</returns>
    TaskHandle Start(Func<CancellationToken, ValueTask<ScriptValue>> body, string? name = null, bool detached = false);

    /// <summary>
    /// Starts a task and, when called inside a slice, runs its first slice immediately inside the current one. For runtime internals such as effect runs.
    /// </summary>
    /// <param name="body">The task body; it receives the task's token.</param>
    /// <param name="name">The name shown in logs.</param>
    /// <param name="detached">Whether the task is a root task.</param>
    /// <returns>The handle.</returns>
    TaskHandle StartNow(Func<CancellationToken, ValueTask<ScriptValue>> body, string? name = null, bool detached = false);

    /// <summary>
    /// Queues work from any thread; it runs as its own slice. This is how input, window and host callbacks reach the instance.
    /// </summary>
    /// <param name="work">The work.</param>
    void Post(Action work);

    /// <summary>
    /// Queues a callback from any thread; it runs as its own slice.
    /// </summary>
    /// <param name="callback">The callback.</param>
    /// <param name="state">The state passed to it.</param>
    void Post(SendOrPostCallback callback, object? state);

    /// <summary>
    /// Runs work as a slice and waits for it; inside a slice it runs at once.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the work has run.</returns>
    ValueTask Run(Action work, CancellationToken cancellation = default);

    /// <summary>
    /// Runs work as a slice and yields its result; inside a slice it runs at once.
    /// </summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="work">The work.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The result of the work.</returns>
    ValueTask<TResult> Run<TResult>(Func<TResult> work, CancellationToken cancellation = default);

    /// <summary>
    /// Cancels a task and every task it started.
    /// </summary>
    /// <param name="task">The task.</param>
    void Cancel(TaskHandle task);

    /// <summary>
    /// Opens an activity that keeps the instance from going idle until the result is disposed.
    /// </summary>
    /// <param name="reason">A description for diagnostics.</param>
    /// <returns>The handle that closes the activity.</returns>
    IDisposable KeepAlive(string reason);

    /// <summary>
    /// Waits until the instance is idle.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the instance is idle.</returns>
    ValueTask WhenIdle(CancellationToken cancellation = default);

    /// <summary>
    /// Watches, until the result is disposed, for a slice that does not end: one that has run longer than the patience is interrupted through <see cref="IExecutionInterrupt.Flag"/>, so that the work queued behind it, cancellation included, gets its turn.
    /// </summary>
    /// <param name="patience">How long one slice may run, in real time.</param>
    /// <param name="interrupted">Called from a pool thread each time a slice is interrupted, or <see langword="null" />.</param>
    /// <returns>The handle that ends the supervision.</returns>
    IDisposable Supervise(TimeSpan patience, Action? interrupted = null);

    /// <summary>
    /// Cancels every task, waits for them to finish (their <c>finally</c> blocks run), and abandons any that outlast the grace period. No wait is unbounded: a slice that runs longer than the grace period is interrupted, and code of abandoned tasks is interrupted from then on.
    /// </summary>
    /// <param name="grace">How long to wait for tasks to wind down, five seconds by default.</param>
    /// <param name="cancellation">Stops waiting.</param>
    /// <returns>A task completing when no task is left.</returns>
    ValueTask Shutdown(TimeSpan? grace = null, CancellationToken cancellation = default);

    /// <summary>
    /// Reports a failure that did not come from an unobserved task.
    /// </summary>
    /// <param name="name">What failed.</param>
    /// <param name="error">The error.</param>
    void ReportFailure(string name, Exception error);

    /// <summary>
    /// Creates schedulers.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a scheduler.
        /// </summary>
        /// <returns>The scheduler.</returns>
        IInstanceScheduler Create();
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IInstanceScheduler Create()
            => new InstanceScheduler();
    }
}

/// <summary>
/// The default scheduler: a serial executor on one dedicated thread with a large stack, because the call depth limit of the language needs far
/// more native stack than a pool thread has. One drain loop runs at a time, so the code of an instance never runs in parallel with itself and
/// work keeps its arrival order. The thread starts with the first work, parks while the queue is empty and ends after a short idle period or at
/// disposal, so instances that are idle or abandoned do not hold threads.
/// </summary>
internal sealed class InstanceScheduler : IInstanceScheduler
{
    /// <summary>
    /// Creates a scheduler whose thread ends after a quarter of a second without work.
    /// </summary>
    public InstanceScheduler()
        : this(TimeSpan.FromMilliseconds(250))
    {
    }

    /// <summary>
    /// Creates a scheduler.
    /// </summary>
    /// <param name="lingerTime">How long the thread waits for more work before it ends.</param>
    public InstanceScheduler(TimeSpan lingerTime)
    {
        this.lingerTime = lingerTime;
        context = new SchedulerContext(this);
    }

    private readonly object gate = new();
    private readonly int stackSize = 256 * 1024 * 1024;
    private readonly TimeSpan lingerTime;
    private readonly Queue<WorkItem> queue = new();
    private readonly HashSet<TaskHandle> live = [];
    private readonly List<ContextCompletion<bool>> settleWaiters = [];
    private readonly List<ContextCompletion<bool>> idleWaiters = [];
    private readonly List<ContextCompletion<bool>> drainedWaiters = [];
    private readonly AsyncLocal<TaskHandle?> currentTask = new();
    private readonly SchedulerContext context;
    private WorkerState worker = WorkerState.None;
    private bool draining;
    private bool disposed;
    private int ownerThread;
    private int activities;
    private long slices;
    private volatile bool halted;
    private volatile bool idleRaised = true;
    private volatile bool shuttingDown;

    /// <inheritdoc />
    public event Action? SliceEnded;

    /// <inheritdoc />
    public event Action? Idled;

    /// <inheritdoc />
    public event Action<TaskFailure>? Failed;

    /// <inheritdoc />
    public bool IsInSlice => Volatile.Read(ref ownerThread) == Environment.CurrentManagedThreadId;

    /// <inheritdoc />
    public bool IsIdle
    {
        get
        {
            lock (gate)
            {
                return live.Count == 0 && activities == 0 && queue.Count == 0;
            }
        }
    }

    /// <inheritdoc />
    public bool IsShuttingDown => shuttingDown;

    /// <inheritdoc />
    public InterruptFlag Flag { get; } = new();

    /// <inheritdoc />
    public int LiveTaskCount
    {
        get
        {
            lock (gate)
            {
                return live.Count;
            }
        }
    }

    /// <inheritdoc />
    public int ActivityCount => Volatile.Read(ref activities);

    /// <inheritdoc />
    public TaskHandle? CurrentTask => currentTask.Value;

    /// <inheritdoc />
    public CancellationToken CurrentToken => currentTask.Value?.Token ?? CancellationToken.None;

    /// <inheritdoc />
    public SynchronizationContext Context => context;

    /// <inheritdoc />
    public TaskHandle Start(Func<CancellationToken, ValueTask<ScriptValue>> body, string? name = null, bool detached = false)
    {
        TaskHandle task = Create(name, detached);
        Post(() => Begin(task, body));
        return task;
    }

    /// <inheritdoc />
    public TaskHandle StartNow(Func<CancellationToken, ValueTask<ScriptValue>> body, string? name = null, bool detached = false)
    {
        TaskHandle task = Create(name, detached);
        if (IsInSlice)
        {
            Begin(task, body);
        }
        else
        {
            Post(() => Begin(task, body));
        }

        return task;
    }

    /// <inheritdoc />
    public void Post(Action work)
        => Post(static state => ((Action)state!)(), work);

    /// <inheritdoc />
    public void Post(SendOrPostCallback callback, object? state)
    {
        lock (gate)
        {
            queue.Enqueue(new WorkItem(callback, state));
            if (draining)
            {
                return;
            }

            draining = true;
            switch (worker)
            {
                case WorkerState.Parked:
                    worker = WorkerState.Active;
                    Monitor.Pulse(gate);
                    return;
                case WorkerState.Active:
                    return;
            }

            worker = WorkerState.Active;
        }

        StartWorker();
    }

    /// <inheritdoc />
    public ValueTask Run(Action work, CancellationToken cancellation = default)
        => new(Run<bool>(
            () =>
            {
                work();
                return true;
            },
            cancellation).AsTask());

    /// <inheritdoc />
    public ValueTask<TResult> Run<TResult>(Func<TResult> work, CancellationToken cancellation = default)
    {
        if (IsInSlice)
        {
            return ValueTask.FromResult(work());
        }

        TaskCompletionSource<TResult> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                source.TrySetResult(work());
            }
            catch (Exception exception)
            {
                source.TrySetException(exception);
            }
        });
        return new ValueTask<TResult>(source.Task.WaitAsync(cancellation));
    }

    /// <inheritdoc />
    public void Cancel(TaskHandle task)
    {
        if (IsInSlice)
        {
            CancelTree(task);
        }
        else
        {
            Post(() => CancelTree(task));
        }
    }

    /// <inheritdoc />
    public IDisposable KeepAlive(string reason)
    {
        idleRaised = false;
        Interlocked.Increment(ref activities);
        return new ActionDisposable(() =>
        {
            Interlocked.Decrement(ref activities);
            Post(static () => { });
        });
    }

    /// <inheritdoc />
    public ValueTask Settle(CancellationToken cancellation = default)
    {
        ContextCompletion<bool> waiter;
        lock (gate)
        {
            if (!draining && queue.Count == 0)
            {
                return ValueTask.CompletedTask;
            }

            waiter = new ContextCompletion<bool>();
            settleWaiters.Add(waiter);
        }

        return Wait(waiter, cancellation);
    }

    /// <inheritdoc />
    public ValueTask WhenIdle(CancellationToken cancellation = default)
    {
        ContextCompletion<bool> waiter;
        lock (gate)
        {
            if (live.Count == 0 && activities == 0 && queue.Count == 0)
            {
                return ValueTask.CompletedTask;
            }

            waiter = new ContextCompletion<bool>();
            idleWaiters.Add(waiter);
        }

        return Wait(waiter, cancellation);
    }

    /// <inheritdoc />
    public IDisposable Supervise(TimeSpan patience, Action? interrupted = null)
    {
        long observed = -1;
        long since = 0;
        TimeSpan period = TimeSpan.FromMilliseconds(Math.Max(10, patience.TotalMilliseconds / 8));
        return new Timer(
            _ =>
            {
                lock (gate)
                {
                    if (!draining || observed != slices)
                    {
                        observed = draining ? slices : -1;
                        since = Environment.TickCount64;
                        return;
                    }

                    if (Flag.IsRaised || Environment.TickCount64 - since < patience.TotalMilliseconds)
                    {
                        return;
                    }

                    Flag.IsRaised = true;
                }

                interrupted?.Invoke();
            },
            null,
            period,
            period);
    }

    /// <inheritdoc />
    public async ValueTask Shutdown(TimeSpan? grace = null, CancellationToken cancellation = default)
    {
        TimeSpan limit = grace ?? TimeSpan.FromSeconds(5);
        shuttingDown = true;
        using IDisposable supervision = Supervise(limit);
        if (!await Within(Run(CancelRoots, cancellation).AsTask(), limit + TimeSpan.FromSeconds(5), cancellation))
        {
            // The thread is stuck in code that cannot be interrupted; nothing more can be done on it.
            Halt();
            Abandon();
            return;
        }

        ContextCompletion<bool>? drained = null;
        lock (gate)
        {
            if (live.Count > 0)
            {
                drained = new ContextCompletion<bool>();
                drainedWaiters.Add(drained);
            }
        }

        if (drained is not null && !await Within(drained.Completion, limit, cancellation))
        {
            Halt();
            await Within(Run(Abandon, cancellation).AsTask(), limit, cancellation);
        }

        if (!await Within(Settle(cancellation).AsTask(), limit, cancellation))
        {
            Halt();
            await Within(Settle(cancellation).AsTask(), limit, cancellation);
        }
    }

    /// <inheritdoc />
    public void ReportFailure(string name, Exception error)
        => Raise(new TaskFailure { Name = name, Error = error });

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Shutdown();
        lock (gate)
        {
            disposed = true;
            Monitor.PulseAll(gate);
        }
    }

    private async ValueTask<bool> Within(Task work, TimeSpan limit, CancellationToken cancellation = default)
    {
        try
        {
            await work.WaitAsync(limit, cancellation);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private void Halt()
    {
        lock (gate)
        {
            halted = true;
            Flag.IsRaised = true;
        }
    }

    private async ValueTask Wait(ContextCompletion<bool> waiter, CancellationToken cancellation = default)
    {
        using CancellationTokenRegistration registration = cancellation.Register(static item => ((ContextCompletion<bool>)item!).SetCanceled(), waiter);
        await waiter.Completion;
    }

    private TaskHandle Create(string? name, bool detached)
    {
        TaskHandle? parent = detached ? null : currentTask.Value;
        TaskHandle task = new(this, name ?? "task", parent);
        parent?.AttachChild(task);
        idleRaised = false;
        lock (gate)
        {
            live.Add(task);
        }

        if (shuttingDown)
        {
            task.MarkCancelRequested();
            Finish(task, TaskState.Cancelled, null, null);
        }

        return task;
    }

    private void Begin(TaskHandle task, Func<CancellationToken, ValueTask<ScriptValue>> body)
    {
        if (!task.MarkRunning())
        {
            return;
        }

        TaskHandle? previousTask = currentTask.Value;
        SynchronizationContext? previousContext = SynchronizationContext.Current;
        currentTask.Value = task;
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            _ = Execute(task, body);
        }
        finally
        {
            currentTask.Value = previousTask;
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
    }

    private async Task Execute(TaskHandle task, Func<CancellationToken, ValueTask<ScriptValue>> body)
    {
        try
        {
            ScriptValue value = await body(task.Token);
            Finish(task, TaskState.Succeeded, value, null);
        }
        catch (OperationCanceledException exception)
        {
            if (task.IsCancellationRequested)
            {
                Finish(task, TaskState.Cancelled, null, null);
            }
            else
            {
                Finish(task, TaskState.Failed, null, ScriptException.CancelledError(exception.Message));
            }
        }
        catch (ScriptException exception) when (task.IsCancellationRequested && exception.Error.Kind.Name == "CancelledError")
        {
            Finish(task, TaskState.Cancelled, null, null);
        }
        catch (Exception exception)
        {
            Finish(task, TaskState.Failed, null, exception);
        }
    }

    private void Finish(TaskHandle task, TaskState state, ScriptValue? value, Exception? error)
    {
        Action? wake = task.Complete(state, value, error);
        if (wake is null)
        {
            return;
        }

        task.Parent?.DetachChild(task);
        bool drained;
        lock (gate)
        {
            live.Remove(task);
            drained = live.Count == 0;
        }

        if (state == TaskState.Failed && !task.IsObserved)
        {
            Raise(new TaskFailure { Name = task.Name, Error = error!, Handle = task });
        }

        wake();
        if (drained)
        {
            ContextCompletion<bool>[] waiters;
            lock (gate)
            {
                waiters = [.. drainedWaiters];
                drainedWaiters.Clear();
            }

            foreach (ContextCompletion<bool> waiter in waiters)
            {
                waiter.SetResult(true);
            }
        }
    }

    private void CancelTree(TaskHandle task)
    {
        foreach (TaskHandle child in task.SnapshotChildren())
        {
            CancelTree(child);
        }

        if (task.IsCompleted)
        {
            return;
        }

        if (task.MarkCancelRequested() == TaskState.Pending)
        {
            Finish(task, TaskState.Cancelled, null, null);
            return;
        }

        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            task.SignalCancellation();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private void CancelRoots()
    {
        TaskHandle[] tasks;
        lock (gate)
        {
            tasks = [.. live];
        }

        foreach (TaskHandle task in tasks.Where(task => task.Parent is null || task.Parent.IsCompleted))
        {
            CancelTree(task);
        }
    }

    private void Abandon()
    {
        TaskHandle[] tasks;
        lock (gate)
        {
            tasks = [.. live];
        }

        foreach (TaskHandle task in tasks)
        {
            task.MarkCancelRequested();
            Finish(task, TaskState.Cancelled, null, null);
        }
    }

    private void Raise(TaskFailure failure)
    {
        try
        {
            Failed?.Invoke(failure);
        }
        catch (Exception)
        {
        }
    }

    private void StartWorker()
    {
        Thread thread = new(Work, stackSize) { Name = "ctrl-instance", IsBackground = true };
        thread.Start();
    }

    private void Work()
    {
        SynchronizationContext.SetSynchronizationContext(context);
        do
        {
            Drain();
        }
        while (Park());
    }

    private bool Park()
    {
        lock (gate)
        {
            if (draining)
            {
                return true;
            }

            if (!disposed)
            {
                worker = WorkerState.Parked;
                Monitor.Wait(gate, lingerTime);
            }

            if (draining)
            {
                return true;
            }

            worker = WorkerState.None;
            return false;
        }
    }

    private void Drain()
    {
        Volatile.Write(ref ownerThread, Environment.CurrentManagedThreadId);
        ContextCompletion<bool>[] settled;
        while (true)
        {
            WorkItem item;
            lock (gate)
            {
                if (!queue.TryDequeue(out item))
                {
                    Volatile.Write(ref ownerThread, 0);
                    draining = false;
                    settled = [.. settleWaiters];
                    settleWaiters.Clear();
                    break;
                }
            }

            RunSlice(item);
        }

        foreach (ContextCompletion<bool> waiter in settled)
        {
            waiter.SetResult(true);
        }
    }

    private void RunSlice(WorkItem item)
    {
        try
        {
            item.Callback(item.State);
        }
        catch (Exception exception)
        {
            Raise(new TaskFailure { Name = "scheduler", Error = exception });
        }

        try
        {
            SliceEnded?.Invoke();
        }
        catch (Exception exception)
        {
            Raise(new TaskFailure { Name = "slice end", Error = exception });
        }

        bool empty;
        lock (gate)
        {
            slices++;
            Flag.IsRaised = halted;
            empty = queue.Count == 0;
        }

        if (empty)
        {
            CheckIdle();
        }
    }

    private void CheckIdle()
    {
        ContextCompletion<bool>[] waiters;
        bool raise;
        lock (gate)
        {
            if (live.Count > 0 || activities > 0)
            {
                idleRaised = false;
                return;
            }

            raise = !idleRaised;
            idleRaised = true;
            waiters = [.. idleWaiters];
            idleWaiters.Clear();
        }

        if (raise)
        {
            try
            {
                Idled?.Invoke();
            }
            catch (Exception exception)
            {
                Raise(new TaskFailure { Name = "idle", Error = exception });
            }
        }

        foreach (ContextCompletion<bool> waiter in waiters)
        {
            waiter.SetResult(true);
        }
    }
}
