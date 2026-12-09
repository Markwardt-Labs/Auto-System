namespace Markwardt.ControlScript;

/// <summary>
/// One running (or ended) script instance of the runtime. The object is stable across restarts: <see cref="Restart"/> keeps the identifier and starts the program again inside it.
/// </summary>
internal interface IInstance
{
    /// <summary>
    /// Occurs after the status changed, after <see cref="ExitCode"/>, <see cref="Result"/> and <see cref="Error"/> were set when the instance ended.
    /// </summary>
    event Action<IInstance>? Changed;

    /// <summary>
    /// Gets the identifier, such as <c>i7</c>, unique in the runtime.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Gets the name given at start, else the application name, else the file name without its extension.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the absolute path of the entry file.
    /// </summary>
    string File { get; }

    /// <summary>
    /// Gets the <c>Description</c> of the <c>application</c>, or <see langword="null" />.
    /// </summary>
    string? Description { get; }

    /// <summary>
    /// Gets the current status.
    /// </summary>
    InstanceStatus Status { get; }

    /// <summary>
    /// Gets the exit code once the instance ended, or <see langword="null" /> while it runs.
    /// </summary>
    int? ExitCode { get; }

    /// <summary>
    /// Gets the result set by <c>Runtime.SetResult</c> or returned from <c>Main</c>, or <see langword="null" />.
    /// </summary>
    ScriptValue? Result { get; }

    /// <summary>
    /// Gets the error that ended the instance as failed, or <see langword="null" />.
    /// </summary>
    ErrorValue? Error { get; }

    /// <summary>
    /// Gets when the instance started.
    /// </summary>
    DateTimeOffset StartedAt { get; }

    /// <summary>
    /// Gets when the instance ended, or <see langword="null" /> while it runs.
    /// </summary>
    DateTimeOffset? EndedAt { get; }

    /// <summary>
    /// Gets how many times the instance was started again after failing (<c>maximumRestarts</c>).
    /// </summary>
    int RestartCount { get; }

    /// <summary>
    /// Gets the instance that started this one, or <see langword="null" />.
    /// </summary>
    IInstance? Parent { get; }

    /// <summary>
    /// Gets who asked for the instance.
    /// </summary>
    string StartedBy { get; }

    /// <summary>
    /// Gets whether the instance's windows render only offscreen.
    /// </summary>
    bool IsHeadless { get; }

    /// <summary>
    /// Gets whether other scripts that hold <c>RunScripts</c> may call this instance's functions and send it messages (<c>Callable: true</c>).
    /// </summary>
    bool IsCallable { get; }

    /// <summary>
    /// Gets whether a reload of the file waits for the user's approval while the running version stays active.
    /// </summary>
    bool ApprovalPending { get; }

    /// <summary>
    /// Gets the number of open windows.
    /// </summary>
    int WindowCount { get; }

    /// <summary>
    /// Gets the inspection and input hooks of the instance's windows, or <see langword="null" /> when it has no windows runtime (it ended).
    /// </summary>
    IUiInspector? Ui { get; }

    /// <summary>
    /// Gets the UI runtime of the instance, which lists its windows by name, or <see langword="null" /> when it ended.
    /// </summary>
    IUiRuntime? UiRuntime { get; }

    /// <summary>
    /// Gets the <c>test</c> entities of the file, for the test runner.
    /// </summary>
    IReadOnlyList<TestDefinition> Tests { get; }

    /// <summary>
    /// Gets the result of the last reload, or <see langword="null" /> when there was none.
    /// </summary>
    ReloadReport? LastReload { get; }

    /// <summary>
    /// Stops the instance: runs <c>on Stop</c>, cancels tasks, closes windows, ends child instances and processes, flushes saved states and releases claims.
    /// </summary>
    /// <param name="cancellation">Stops waiting; the stop itself continues.</param>
    /// <returns>A task completing when the instance has ended.</returns>
    ValueTask Stop(CancellationToken cancellation = default);

    /// <summary>
    /// Stops the instance and starts the file again inside the same object, with the same arguments and identifier.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the new run has started.</returns>
    ValueTask Restart(CancellationToken cancellation = default);

    /// <summary>
    /// Reloads the file from disk as a hot reload does: re-parses and re-analyzes it, applies it only when it is valid and trusted, and keeps states and windows.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The report, which says why a rejected reload was rejected.</returns>
    ValueTask<ReloadReport> Reload(CancellationToken cancellation = default);

    /// <summary>
    /// Calls a public top-level function of the program.
    /// </summary>
    /// <param name="function">The function name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> for an unknown or private function, or whatever the function throws.</exception>
    ValueTask<ScriptValue> Call(string function, IReadOnlyList<ScriptValue> arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Evaluates an expression or statements in the top-level scope of the program, where states can be read and changed.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="cancellation">Cancels the evaluation.</param>
    /// <returns>The value of the last expression.</returns>
    /// <exception cref="ScriptException">The code does not parse or throws.</exception>
    ValueTask<ScriptValue> Evaluate(string code, CancellationToken cancellation = default);

    /// <summary>
    /// Delivers a message to the <c>on Message</c> handlers.
    /// </summary>
    /// <param name="message">A JSON-compatible value.</param>
    /// <param name="cancellation">Cancels the wait for the delivery.</param>
    /// <returns>A task completing when the handlers ran.</returns>
    ValueTask Send(ScriptValue message, CancellationToken cancellation = default);

    /// <summary>
    /// Reads the newest log entries.
    /// </summary>
    /// <param name="count">The most entries to return.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The entries, oldest first.</returns>
    ValueTask<IReadOnlyList<LogEntry>> Logs(int count, CancellationToken cancellation = default);

    /// <summary>
    /// Calls a handler for every log entry the instance writes from now on.
    /// </summary>
    /// <param name="handler">The handler, which must not block.</param>
    /// <returns>A disposable that unsubscribes.</returns>
    IDisposable SubscribeLogs(Action<LogEntry> handler);

    /// <summary>
    /// Describes the live instance: states, timers, services and trays.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The inspection.</returns>
    ValueTask<InstanceInspection> Inspect(CancellationToken cancellation = default);

    /// <summary>
    /// Waits until the instance has ended.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>How it ended.</returns>
    ValueTask<InstanceOutcome> Wait(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Instance : IInstance, IInstanceFamily
{
    /// <summary>
    /// Creates an instance that has not loaded anything yet.
    /// </summary>
    /// <param name="services">The services of the runtime.</param>
    /// <param name="identifier">The identifier.</param>
    /// <param name="request">What to start.</param>
    public Instance(InstanceServices services, string identifier, StartRequest request)
    {
        this.services = services;
        this.request = request;
        Id = identifier;
        Name = request.Name ?? Path.GetFileNameWithoutExtension(request.File);
        File = Path.GetFullPath(request.File);
        StartedAt = services.Clock.Now;
        Depth = request.Parent is IInstanceFamily family ? family.Depth + 1 : 0;
        IsHeadless = services.Options.Headless || request.Headless;
        (request.Parent as IInstanceFamily)?.AddChild(this, request.Detached);
    }

    private readonly InstanceServices services;
    private readonly StartRequest request;
    private readonly Lock gate = new();
    private readonly List<(IInstance Child, bool Detached)> children = [];
    private TaskCompletionSource<InstanceOutcome> finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool restarting;
    private InstanceRun? run;
    private InstanceStatus status = InstanceStatus.Starting;
    private bool stoppedOnRequest;
    private bool isDiscarded;

    /// <inheritdoc />
    public event Action<IInstance>? Changed;

    /// <inheritdoc />
    public string Id { get; }

    /// <inheritdoc />
    public string Name { get; private set; }

    /// <inheritdoc />
    public string File { get; private set; }

    /// <inheritdoc />
    public string? Description => run?.Application?.Description;

    /// <inheritdoc />
    public InstanceStatus Status => status;

    /// <inheritdoc />
    public int? ExitCode { get; private set; }

    /// <inheritdoc />
    public ScriptValue? Result { get; private set; }

    /// <inheritdoc />
    public ErrorValue? Error { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset StartedAt { get; }

    /// <inheritdoc />
    public DateTimeOffset? EndedAt { get; private set; }

    /// <inheritdoc />
    public int RestartCount { get; private set; }

    /// <inheritdoc />
    public IInstance? Parent => request.Parent;

    /// <inheritdoc />
    public string StartedBy => request.StartedBy;

    /// <inheritdoc />
    public bool IsHeadless { get; }

    /// <inheritdoc />
    public bool IsCallable => run?.Application?.Callable == true;

    /// <inheritdoc />
    public bool ApprovalPending => run?.ApprovalPending == true;

    /// <inheritdoc />
    public int WindowCount => IsActive ? run?.Ui?.Windows.Registry.Windows.Count ?? 0 : 0;

    /// <inheritdoc />
    public IUiInspector? Ui => IsActive ? run?.Ui?.Inspector : null;

    /// <inheritdoc />
    public IUiRuntime? UiRuntime => IsActive ? run?.Ui : null;

    /// <inheritdoc />
    public IReadOnlyList<TestDefinition> Tests => run?.Program?.Definitions.OfType<TestDefinition>().ToList() ?? [];

    /// <inheritdoc />
    public ReloadReport? LastReload => run?.LastReload;

    /// <inheritdoc />
    public int Depth { get; }

    /// <inheritdoc />
    public int LiveChildren
    {
        get
        {
            lock (gate)
            {
                return children.Count(entry => entry.Child.Status is InstanceStatus.Starting or InstanceStatus.Running or InstanceStatus.Stopping);
            }
        }
    }

    /// <summary>
    /// Gets the application entity of the loaded program, or <see langword="null" />.
    /// </summary>
    public ApplicationDefinition? Application => run?.Application;

    private bool IsActive => status is InstanceStatus.Starting or InstanceStatus.Running or InstanceStatus.Stopping;

    private InstanceRun ActiveRun => IsActive && run is not null ? run : throw ScriptException.UnsupportedError($"The instance {Name} has ended");

    /// <inheritdoc />
    public void AddChild(IInstance child, bool detached)
    {
        lock (gate)
        {
            children.Add((child, detached));
        }
    }

    /// <summary>
    /// Creates the first run and loads and analyzes the program, which runs no script code.
    /// </summary>
    /// <param name="cancellation">Cancels the load.</param>
    /// <returns>A task completing when the program is loaded.</returns>
    /// <exception cref="InstanceStartException">The load failed.</exception>
    public async ValueTask Load(CancellationToken cancellation = default)
    {
        run = CreateRun();
        await run.Load(cancellation);
        File = run.File;
        if (request.Name is null && run.Application?.DisplayName is string application)
        {
            Name = application;
        }
    }

    /// <summary>
    /// Checks trust and starts the program.
    /// </summary>
    /// <param name="cancellation">Cancels the start.</param>
    /// <returns>A task completing when the instance runs.</returns>
    /// <exception cref="InstanceStartException">Approval was declined or startup failed.</exception>
    public async ValueTask Begin(CancellationToken cancellation = default)
    {
        InstanceRun current = run!;
        await current.Approve(cancellation);
        await current.Launch(cancellation);
    }

    /// <summary>
    /// Throws a loaded but never started instance away.
    /// </summary>
    /// <returns>A task completing when its resources are released.</returns>
    public async ValueTask Discard()
    {
        isDiscarded = true;
        if (run is not null)
        {
            await run.DisposeAsync();
        }

        status = InstanceStatus.Stopped;
    }

    /// <inheritdoc />
    public async ValueTask Stop(CancellationToken cancellation = default)
    {
        stoppedOnRequest = true;
        if (run is not null && IsActive)
        {
            await run.Stop(cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask Restart(CancellationToken cancellation = default)
    {
        stoppedOnRequest = true;
        restarting = true;
        try
        {
            if (run is not null && IsActive)
            {
                await run.Stop(cancellation);
            }

            stoppedOnRequest = false;
            await StartRun(cancellation);
        }
        finally
        {
            restarting = false;
        }
    }

    /// <inheritdoc />
    public async ValueTask<ReloadReport> Reload(CancellationToken cancellation = default)
        => await ActiveRun.Reload(cancellation);

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Call(string function, IReadOnlyList<ScriptValue> arguments, CancellationToken cancellation = default)
        => await ActiveRun.Call(function, arguments, cancellation);

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Evaluate(string code, CancellationToken cancellation = default)
        => await ActiveRun.Evaluate(code, cancellation);

    /// <inheritdoc />
    public async ValueTask Send(ScriptValue message, CancellationToken cancellation = default)
        => await ActiveRun.Send(message, cancellation);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<LogEntry>> Logs(int count, CancellationToken cancellation = default)
        => await services.Host.Log.Read(Id, count, cancellation);

    /// <inheritdoc />
    public IDisposable SubscribeLogs(Action<LogEntry> handler)
        => services.Host.Log.Subscribe(entry =>
        {
            if (entry.Instance == Id)
            {
                handler(entry);
            }
        });

    /// <inheritdoc />
    public async ValueTask<InstanceInspection> Inspect(CancellationToken cancellation = default)
        => await ActiveRun.Inspect(cancellation);

    /// <inheritdoc />
    public async ValueTask<InstanceOutcome> Wait(CancellationToken cancellation = default)
        => await finished.Task.WaitAsync(cancellation);

    private InstanceRun CreateRun()
    {
        InstanceRun created = new(services, Id, request, this, StopChildren);
        created.StatusChanged += OnStatusChanged;
        created.Ended += OnEnded;
        return created;
    }

    private async ValueTask StartRun(CancellationToken cancellation = default)
    {
        status = InstanceStatus.Starting;
        if (finished.Task.IsCompleted)
        {
            finished = new TaskCompletionSource<InstanceOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        ExitCode = null;
        Error = null;
        Result = null;
        EndedAt = null;
        run = CreateRun();
        await run.Load(cancellation);
        await run.Approve(cancellation);
        await run.Launch(cancellation);
        Changed?.Invoke(this);
    }

    private async ValueTask StopChildren()
    {
        List<IInstance> toStop;
        lock (gate)
        {
            toStop = [.. children.Where(entry => !entry.Detached).Select(entry => entry.Child)];
        }

        foreach (IInstance child in toStop)
        {
            await child.Stop();
        }
    }

    private void OnStatusChanged(InstanceStatus value)
    {
        if (value is InstanceStatus.Stopped or InstanceStatus.Failed || isDiscarded)
        {
            return;
        }

        status = value;
        Changed?.Invoke(this);
    }

    private void OnEnded(InstanceOutcome outcome)
    {
        if (isDiscarded)
        {
            return;
        }

        ExitCode = outcome.ExitCode;
        Result = outcome.Result;
        Error = outcome.Error;
        EndedAt = services.Clock.Now;
        status = outcome.Status;
        bool restart = outcome.Status == InstanceStatus.Failed && !stoppedOnRequest && RestartCount < request.MaximumRestarts;
        Changed?.Invoke(this);
        if (restart)
        {
            _ = RestartAfterDelay();
            return;
        }

        if (!restarting)
        {
            finished.TrySetResult(outcome);
        }
    }

    private async Task RestartAfterDelay()
    {
        try
        {
            await services.Clock.Sleep(request.RestartDelay);
            if (stoppedOnRequest)
            {
                finished.TrySetResult(new InstanceOutcome { Status = status, ExitCode = ExitCode ?? 1, Result = Result, Error = Error });
                return;
            }

            RestartCount++;
            await StartRun(CancellationToken.None);
        }
        catch (Exception exception) when (exception is InstanceStartException or ScriptException or OperationCanceledException)
        {
            status = InstanceStatus.Failed;
            ExitCode ??= 1;
            finished.TrySetResult(new InstanceOutcome { Status = InstanceStatus.Failed, ExitCode = ExitCode ?? 1, Result = Result, Error = Error });
            Changed?.Invoke(this);
        }
    }
}
