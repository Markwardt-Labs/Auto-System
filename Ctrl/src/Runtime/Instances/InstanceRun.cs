namespace Markwardt.ControlScript;

/// <summary>
/// One run of a script inside an instance: its scheduler, reactive graph, program, host context, windows and entities, from loading the files to releasing everything when it ends. An instance that restarts gets a new run.
/// </summary>
internal interface IInstanceRun : IEntityContext, IAsyncDisposable
{
    /// <summary>
    /// Occurs when the status of the run changed.
    /// </summary>
    event Action<InstanceStatus>? StatusChanged;

    /// <summary>
    /// Occurs once, when the run has stopped and released everything.
    /// </summary>
    event Action<InstanceOutcome>? Ended;

    /// <summary>
    /// Gets the status.
    /// </summary>
    InstanceStatus Status { get; }

    /// <summary>
    /// Gets the resolved absolute path of the entry file, once loaded.
    /// </summary>
    string File { get; }

    /// <summary>
    /// Gets the loaded program, once <see cref="Load"/> ran.
    /// </summary>
    IScriptProgram Program { get; }

    /// <summary>
    /// Gets the evaluated <c>application</c> entity, or <see langword="null" />.
    /// </summary>
    ApplicationDefinition? Application { get; }

    /// <summary>
    /// Gets the storage name of the application, once <see cref="Prepare"/> ran.
    /// </summary>
    string StorageName { get; }

    /// <summary>
    /// Gets the host context, once <see cref="Prepare"/> ran.
    /// </summary>
    IInstanceContext Context { get; }

    /// <summary>
    /// Gets the UI runtime, once launched and until the run ended.
    /// </summary>
    IUiRuntime? Ui { get; }

    /// <summary>
    /// Gets whether the run's windows are offscreen.
    /// </summary>
    bool IsHeadless { get; }

    /// <summary>
    /// Gets or sets the result set by <c>Runtime.SetResult</c> or returned from <c>Main</c>.
    /// </summary>
    ScriptValue? Result { get; set; }

    /// <summary>
    /// Gets the last reload report.
    /// </summary>
    ReloadReport? LastReload { get; }

    /// <summary>
    /// Gets the warnings about saved data that could not be restored.
    /// </summary>
    IReadOnlyList<string> Warnings { get; }

    /// <summary>
    /// Reads and parses the files into one snapshot, analyzes them and evaluates the <c>application</c> entity. Nothing else runs.
    /// </summary>
    /// <param name="cancellation">Cancels the load.</param>
    /// <returns>A task completing when the program is loaded.</returns>
    /// <exception cref="InstanceStartException">The file is missing, does not parse or analyzes with errors.</exception>
    ValueTask Load(CancellationToken cancellation = default);

    /// <summary>
    /// Claims the application's storage and builds the host context.
    /// </summary>
    /// <param name="cancellation">Cancels the preparation.</param>
    /// <returns>A task completing when the run may execute.</returns>
    /// <exception cref="InstanceStartException">Another file holds the application's name.</exception>
    ValueTask Prepare(CancellationToken cancellation = default);

    /// <summary>
    /// Runs the top-level code, opens the windows, runs <c>on Start</c> handlers, starts the timers and services and starts <c>Main</c>.
    /// </summary>
    /// <param name="cancellation">Cancels the start.</param>
    /// <returns>A task completing when startup is done; <c>Main</c> may still run.</returns>
    ValueTask Launch(CancellationToken cancellation = default);

    /// <summary>
    /// Asks the run to stop without waiting. The first request decides the exit code.
    /// </summary>
    /// <param name="exitCode">The exit code, or <see langword="null" /> to keep the one that is set, else 0.</param>
    /// <param name="error">The error that ends the run as failed, or <see langword="null" />.</param>
    void RequestStop(int? exitCode, ErrorValue? error = null);

    /// <summary>
    /// Stops the run and waits for it to end.
    /// </summary>
    /// <param name="cancellation">Stops waiting.</param>
    /// <returns>How the run ended.</returns>
    ValueTask<InstanceOutcome> Stop(CancellationToken cancellation = default);

    /// <summary>
    /// Waits for the run to end.
    /// </summary>
    /// <param name="cancellation">Stops waiting.</param>
    /// <returns>How the run ended.</returns>
    ValueTask<InstanceOutcome> Wait(CancellationToken cancellation = default);

    /// <summary>
    /// Calls a public top-level function.
    /// </summary>
    /// <param name="function">The function name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The result.</returns>
    ValueTask<ScriptValue> Call(string function, IReadOnlyList<ScriptValue> arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Evaluates code in the top-level scope.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="cancellation">Cancels the evaluation.</param>
    /// <returns>The value of the last expression.</returns>
    ValueTask<ScriptValue> Evaluate(string code, CancellationToken cancellation = default);

    /// <summary>
    /// Delivers a message to the <c>on Message</c> handlers.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the handlers ran.</returns>
    ValueTask Send(ScriptValue message, CancellationToken cancellation = default);

    /// <summary>
    /// Describes the live run.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The inspection.</returns>
    ValueTask<InstanceInspection> Inspect(CancellationToken cancellation = default);

    /// <summary>
    /// Hot reloads the file.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The report.</returns>
    ValueTask<ReloadReport> Reload(CancellationToken cancellation = default);

    /// <summary>
    /// Writes a log entry of the instance.
    /// </summary>
    /// <param name="level">The member name of <c>LogLevel</c>.</param>
    /// <param name="message">The message.</param>
    /// <param name="error">The error behind an error entry, or <see langword="null" />.</param>
    void Log(string level, string message, ErrorValue? error = null);
}

/// <inheritdoc />
internal sealed partial class InstanceRun : IInstanceRun, IReloadTarget
{
    /// <summary>
    /// Creates a run that has not loaded anything yet.
    /// </summary>
    /// <param name="services">The services of the runtime.</param>
    /// <param name="identifier">The identifier of the instance.</param>
    /// <param name="request">What to start.</param>
    /// <param name="instance">The instance the run belongs to.</param>
    /// <param name="stopChildren">Stops the child instances of the instance.</param>
    public InstanceRun(InstanceServices services, string identifier, StartRequest request, IInstance instance, Func<ValueTask> stopChildren)
    {
        this.services = services;
        this.identifier = identifier;
        this.request = request;
        this.instance = instance;
        this.stopChildren = stopChildren;
        IsHeadless = services.Options.Headless || request.Headless;
        Scheduler = new InstanceScheduler();
        Graph = new ReactiveGraph(Scheduler);
        Entities = new EntityHost(this);
        states.Rejected += OnStateRejected;
    }

    private readonly Regex location = new(@"\((?<file>.+):(?<line>\d+):(?<column>\d+)\)$", RegexOptions.Compiled);
    private readonly InstanceServices services;
    private readonly string identifier;
    private readonly StartRequest request;
    private readonly IInstance instance;
    private readonly Func<ValueTask> stopChildren;
    private readonly ForwardingStateStore states = new();
    private readonly UiRuntimeAccessor uiAccessor = new();
    private readonly TaskCompletionSource<InstanceOutcome> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<string> warnings = [];
    private readonly Lock gate = new();
    private readonly List<IDisposable> registrations = [];
    private int stopping;
    private int? exitCode;
    private ErrorValue? failure;
    private CancellationTokenSource? watchers;
    private bool recheckScheduled;
    private AnalysisResult? analysis;
    private RuntimeLibrary? runtimeLibrary;
    private ReloadWatcher? watcher;
    private IReloader? reloader;

    /// <inheritdoc />
    public event Action<InstanceStatus>? StatusChanged;

    /// <inheritdoc />
    public event Action<InstanceOutcome>? Ended;

    /// <inheritdoc />
    public InstanceStatus Status { get; private set; } = InstanceStatus.Starting;

    /// <inheritdoc />
    public string File { get; private set; } = string.Empty;

    /// <inheritdoc />
    public IScriptProgram Program { get; set; } = null!;

    /// <inheritdoc />
    public ApplicationDefinition? Application { get; set; }

    /// <inheritdoc />
    public IInstanceContext Context { get; private set; } = null!;

    /// <inheritdoc />
    public IUiRuntime? Ui { get; set; }


    /// <inheritdoc />
    public bool IsHeadless { get; }


    /// <inheritdoc />
    public ScriptValue? Result { get; set; }

    /// <inheritdoc />
    public ReloadReport? LastReload { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<string> Warnings
    {
        get
        {
            lock (gate)
            {
                return [.. warnings];
            }
        }
    }

    /// <inheritdoc />
    public IInstanceScheduler Scheduler { get; }

    /// <inheritdoc />
    public IReactiveGraph Graph { get; }

    /// <inheritdoc />
    public IClock Clock => services.Clock;

    /// <inheritdoc />
    public ITrayHost? Trays => services.Options.Trays;

    /// <inheritdoc />
    public IEvaluator Evaluator => Program.Evaluator;

    /// <summary>
    /// Gets the entities of the run.
    /// </summary>
    public IEntityHost Entities { get; }

    /// <summary>
    /// Gets the registry of built-ins of the run.
    /// </summary>
    public IBuiltinRegistry Registry { get; private set; } = null!;

    /// <summary>
    /// Gets the value operations of the run.
    /// </summary>
    public IValueOperations Operations { get; private set; } = null!;

    /// <summary>
    /// Gets the services of the runtime.
    /// </summary>
    public InstanceServices Services => services;

    /// <summary>
    /// Gets the instance the run belongs to.
    /// </summary>
    public IInstance Instance => instance;

    /// <summary>
    /// Gets what the run was started with.
    /// </summary>
    public StartRequest Request => request;

    /// <summary>
    /// Gets the storage name of the application.
    /// </summary>
    public string StorageName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the load options the program was loaded with, without a handoff.
    /// </summary>
    public ProgramLoadOptions LoadOptions { get; private set; } = null!;

    /// <summary>
    /// Gets the program loader.
    /// </summary>
    public IProgramLoader Loader { get; private set; } = null!;

    /// <summary>
    /// Gets the exit code set so far, or <see langword="null" />.
    /// </summary>
    public int? ExitCode => exitCode;

    private bool KeepAlive => Application?.KeepAlive == true || request.IsTest;

    /// <inheritdoc />
    public async ValueTask Load(CancellationToken cancellation = default)
    {
        IPathContext paths = new SystemPathContext();
        string path = Path.GetFullPath(request.File);
        if (!System.IO.File.Exists(path))
        {
            throw new InstanceStartException(InstanceStartFailure.NotFound, $"The file '{path}' does not exist");
        }

        File = paths.ResolveSymbolicLinks(path);
        BuildRegistry();
        IModuleSource source = new FileModuleSource();
        Loader = new ProgramLoader(source, new ISourceParser.Factory().Create(), Registry, Operations, new ImportResolver(source, paths), paths);
        LoadOptions = new ProgramLoadOptions { Reactive = Graph, Arguments = request.Arguments, LibraryDirectory = services.LibraryDirectory, StateStore = states, Policies = new FunctionPolicies(Scheduler, services.Clock), Interrupt = Scheduler, ProgramName = Path.GetFileNameWithoutExtension(path) };
        try
        {
            Program = await Loader.Load(File, LoadOptions, cancellation);
        }
        catch (ProgramLoadException exception)
        {
            throw new InstanceStartException(InstanceStartFailure.Diagnostics, exception.Message, exception.Diagnostics);
        }

        AnalysisResult result = await Analyze(Program, cancellation);
        if (result.HasErrors)
        {
            List<Diagnostic> errors = [.. result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];
            Program.Dispose();
            throw new InstanceStartException(InstanceStartFailure.Diagnostics, $"{File} has {errors.Count} error{(errors.Count == 1 ? string.Empty : "s")}:\n{string.Join('\n', errors.Select(error => error.ToString()))}", errors);
        }

        Application = await EvaluateApplication(Program, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Prepare(CancellationToken cancellation = default)
    {
        StorageName = services.Names.StorageName(Application?.DisplayName, File);
        string working = request.WorkingDirectory ?? Path.GetDirectoryName(File) ?? Directory.GetCurrentDirectory();
        Context = services.Host.CreateContext(identifier, working, StorageName, request.Isolated, request.Console);
        registrations.Add(services.Router.Register(Scheduler, Context));
        if (Application?.DisplayName is not null)
        {
            await services.Host.Claims.Claim(StorageName, File, Application.SharedStorage, cancellation);
        }

        states.Target = services.Host.StateStores.Create(Context);
    }

    /// <inheritdoc />
    public async ValueTask Launch(CancellationToken cancellation = default)
    {
        Ui = CreateUi(Program);
        uiAccessor.Fallback = Ui;
        Scheduler.Failed += OnFailure;
        Scheduler.Idled += OnIdled;
        Ui.Windows.Registry.LastWindowClosed += OnLastWindowClosed;
        Ui.Host.Lost += OnDisplayLost;
        TaskHandle startup = StartTask(async token =>
        {
            await Program.Initialize(token);
            await Entities.Attach(Program, token);
            if (request.IsTest)
            {
                await Entities.Handlers.Run("Prepare", [], token);
            }

            await Ui.Start(token);
            await Entities.Handlers.Run("Start", [], token);
            Entities.Launch();
            if (!request.IsTest)
            {
                StartTask(RunMain, "Main");
            }

            return NullValue.Instance;
        }, "startup");
        try
        {
            await startup.Wait(cancellation);
        }
        catch (ExitRequestedException exit)
        {
            RequestStop(exit.Code);
        }
        catch (ScriptException exception) when (exception.Error.Kind.Name == "CancelledError" && Volatile.Read(ref stopping) == 1)
        {
        }
        catch (ScriptException exception)
        {
            RequestStop(1, exception.Error);
            await completion.Task.WaitAsync(cancellation);
            throw new InstanceStartException(InstanceStartFailure.Failed, exception.Message);
        }

        if (Volatile.Read(ref stopping) == 0)
        {
            SetStatus(InstanceStatus.Running);
            StartWatchers();
            if (services.Options.WatchFiles)
            {
                watcher = new ReloadWatcher(WatchedReload, TimeSpan.FromMilliseconds(150));
                watcher.Watch(Program.Modules.Select(module => module.Snapshot.Path));
            }
            // This is queued behind the first slice of Main, which may never end; whoever started the instance must not wait for that.
            try
            {
                await Scheduler.Run(CheckIdle, cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(1), cancellation);
            }
            catch (TimeoutException)
            {
            }
        }
    }

    /// <inheritdoc />
    public void RequestStop(int? code, ErrorValue? error = null)
    {
        lock (gate)
        {
            if (code is not null && exitCode is null)
            {
                exitCode = code;
            }

            failure ??= error;
        }

        if (Interlocked.Exchange(ref stopping, 1) == 0)
        {
            _ = Task.Run(StopCore);
        }
    }

    /// <inheritdoc />
    public async ValueTask<InstanceOutcome> Stop(CancellationToken cancellation = default)
    {
        RequestStop(null);
        return await Wait(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<InstanceOutcome> Wait(CancellationToken cancellation = default)
        => await completion.Task.WaitAsync(cancellation);

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Call(string function, IReadOnlyList<ScriptValue> arguments, CancellationToken cancellation = default)
    {
        FunctionValue found = Program.FindFunction(function) is { Callable: ScriptFunction } value && Program.Entry.FindExport(function) is not null
            ? value
            : throw ScriptException.ReferenceError($"The program declares no public function '{function}'");
        return await StartTask(async token => await found.Callable.Invoke(CallArguments.Of([.. arguments]), token), $"call {function}").Wait(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Evaluate(string code, CancellationToken cancellation = default)
    {
        ParseResult parsed = new ISourceParser.Factory().Create().Parse(new SourceText("eval", code), ParseMode.Module);
        if (parsed.HasErrors)
        {
            throw ScriptException.ParseError(string.Join('\n', parsed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString())));
        }

        ModuleSyntax module = (ModuleSyntax)parsed.Tree;
        return await StartTask(async token => await Program.Evaluator.Execute(module.Statements, Program.Entry.Scope, "eval", token), "eval").Wait(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Send(ScriptValue message, CancellationToken cancellation = default)
    {
        if (!Entities.Handlers.Has("Message"))
        {
            Log("Warning", $"A message was sent but the script has no 'on Message' handler: {message.Describe()}");
            return;
        }

        await StartTask(async token =>
        {
            await Entities.Handlers.Run("Message", [message], token);
            return NullValue.Instance;
        }, "message").Wait(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<InstanceInspection> Inspect(CancellationToken cancellation = default)
        => await Scheduler.Run(
            () =>
            {
                List<InstanceStateInfo> list = [];
                foreach (StateDefinition state in Program.Definitions.OfType<StateDefinition>())
                {
                    string text = state.Variable.IsSecret ? "***" : state.Variable.IsInitialized ? Describe(state.Variable.Read()) : "<uninitialized>";
                    list.Add(new InstanceStateInfo { Name = state.Name, Value = text, IsSecret = state.Variable.IsSecret });
                }

                return new InstanceInspection { States = list, Entities = Entities.Describe(), Warnings = Warnings, Windows = [.. (Ui?.Windows.Registry.Windows ?? []).Select(window => window.Definition.Name)] };
            },
            cancellation);

    /// <inheritdoc />
    public async ValueTask<ReloadReport> Reload(CancellationToken cancellation = default)
    {
        reloader ??= new Reloader(this);
        ReloadReport report = await reloader.Reload(cancellation);
        // A rejected version may import files the running one does not, and the fix may be made in one of them. The files are watched before the report is visible, so that a fix made as soon as it is seen is not missed.
        watcher?.Watch(Program.Modules.Select(module => module.Snapshot.Path).Concat(report.AttemptedFiles));
        LastReload = report;

        StatusChanged?.Invoke(Status);
        return report;
    }

    private async ValueTask<bool> HasChangedOnDisk()
    {
        foreach (IScriptModule module in Program.Modules)
        {
            try
            {
                byte[] bytes = await System.IO.File.ReadAllBytesAsync(module.Snapshot.Path);
                if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != module.Snapshot.Hash)
                {
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return true;
            }
        }

        return false;
    }

    private async ValueTask WatchedReload()
    {
        if (Status != InstanceStatus.Running || !await HasChangedOnDisk())
        {
            return;
        }

        try
        {
            await Reload();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Log("Error", $"Reload failed: {exception.Message}");
        }
    }

    /// <inheritdoc />
    public TaskHandle StartTask(Func<CancellationToken, ValueTask<ScriptValue>> body, string name)
        => Scheduler.Start(
            async token =>
            {
                using IDisposable scope = Enter();
                return await body(token);
            },
            name);

    /// <inheritdoc />
    public IDisposable Enter()
        => Context is null ? new ActionDisposable(() => { }) : services.Router.Enter(Context);

    /// <inheritdoc />
    public void ReportError(string source, Exception error)
    {
        if (error is ExitRequestedException exit)
        {
            RequestStop(exit.Code);
            return;
        }

        if (error is OperationCanceledException || error is ScriptException { Error.Kind.Name: "CancelledError" })
        {
            return;
        }

        if (error is ScriptException script && Entities.Handlers.Has("Error") && !source.StartsWith("on Error", StringComparison.Ordinal))
        {
            StartTask(
                async token =>
                {
                    try
                    {
                        await Entities.Handlers.Run("Error", [script.Error], token);
                    }
                    catch (Exception inner) when (inner is not OperationCanceledException)
                    {
                        Log("Error", $"on Error failed: {inner.Message}", (inner as ScriptException)?.Error);
                    }

                    return NullValue.Instance;
                },
                "on Error");
            return;
        }

        Log("Error", error is ScriptException exception ? exception.Message : $"{source}: {error.Message}", (error as ScriptException)?.Error);
    }

    /// <inheritdoc />
    public void Warn(string message)
        => Log("Warning", message);

    /// <inheritdoc />
    public void Log(string level, string message, ErrorValue? error = null)
    {
        string? file = null;
        int? line = null;
        int? column = null;
        List<string> stack = [];
        if (error is not null)
        {
            stack = [.. error.StackTrace.Items.Select(frame => frame.ToText())];
            Match match = stack.Count > 0 ? location.Match(stack[0]) : Match.Empty;
            if (match.Success)
            {
                file = match.Groups["file"].Value;
                line = int.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture);
                column = int.Parse(match.Groups["column"].Value, CultureInfo.InvariantCulture);
            }
        }

        _ = services.Host.Log.Write(new LogEntry { Time = services.Clock.Now, Instance = identifier, Level = level, Message = message, Kind = error?.Kind.Name, File = file, Line = line, Column = column, StackTrace = stack, Data = error?.Data is NullValue ? null : error?.Data });
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        RequestStop(null);
        await completion.Task;
    }

    private string Describe(ScriptValue value)
    {
        string text = value.Describe();
        return text.Length > 400 ? text[..400] + "..." : text;
    }

    private void SetStatus(InstanceStatus status)
    {
        if (Status == status)
        {
            return;
        }

        Status = status;
        StatusChanged?.Invoke(status);
    }

    private void OnStateRejected(StateKey key, string reason)
    {
        string message = $"The saved value of the state '{key.Key}' could not be restored and was kept under rejected: {reason}";
        lock (gate)
        {
            warnings.Add(message);
        }

        Log("Warning", message);
    }

    private void OnFailure(TaskFailure taskFailure)
        => ReportError(taskFailure.Name, taskFailure.Error);

    private void OnIdled()
        => CheckIdle();

    private void OnLastWindowClosed(WindowRegistryEvent closed)
        => CheckIdle();

    // An instance without windows can go on; one whose windows can no longer be seen or used would only linger.
    private void OnDisplayLost()
    {
        if (Ui is not { Windows.Registry.Windows.Count: > 0 })
        {
            return;
        }

        ErrorValue error = ScriptException.InputOutputError("The connection to the display was lost").Error;
        Log("Error", error.Message, error);
        RequestStop(1, error);
    }

    private void CheckIdle()
    {
        if (Status != InstanceStatus.Running || KeepAlive || !Scheduler.IsIdle)
        {
            return;
        }

        if (Context.Children.RunningCount > 0)
        {
            if (!recheckScheduled)
            {
                recheckScheduled = true;
                _ = Task.Delay(250).ContinueWith(_ => Scheduler.Post(() =>
                {
                    recheckScheduled = false;
                    CheckIdle();
                }));
            }

            return;
        }

        RequestStop(null);
    }

    private async ValueTask<ScriptValue> RunMain(CancellationToken cancellation = default)
    {
        try
        {
            MainResult main = await Program.RunMain(cancellation);
            switch (main.Outcome)
            {
                case MainOutcome.Help:
                    await services.Host.Output.Print(main.UsageText ?? string.Empty, cancellation);
                    RequestStop(0);
                    break;
                case MainOutcome.UsageError:
                    await Context.Console.WriteError($"{main.ErrorMessage}\n{main.UsageText}", cancellation);
                    Log("Error", main.ErrorMessage ?? "Invalid arguments");
                    RequestStop(main.ExitCode == 0 ? 64 : main.ExitCode);
                    break;
                case MainOutcome.ExitRequested:
                    RequestStop(main.ExitCode);
                    break;
                case MainOutcome.Completed:
                    lock (gate)
                    {
                        if (main.Result is not NullValue && Result is null)
                        {
                            Result = main.Result;
                        }

                        exitCode ??= main.ExitCode == 0 ? null : main.ExitCode;
                    }

                    if (main.ExitCode != 0)
                    {
                        RequestStop(main.ExitCode);
                    }

                    break;
            }
        }
        catch (ExitRequestedException exit)
        {
            RequestStop(exit.Code);
        }
        catch (ScriptException exception) when (exception.Error.Kind.Name != "CancelledError")
        {
            Log("Error", exception.Message, exception.Error);
            RequestStop(1, exception.Error);
        }
        catch (Exception exception) when (exception is not (OperationCanceledException or ScriptException))
        {
            // Left to the scheduler, such a failure is only logged, and the instance then goes idle and reports success.
            string message = exception is OutOfMemoryException ? "The script ran out of memory" : exception.Message;
            Log("Error", message);
            RequestStop(1, new ErrorValue(BuiltinEnumerations.ErrorKind.Member("UserError"), message));
        }

        return NullValue.Instance;
    }

    // Every wait here is bounded, and a slice that does not end is interrupted, so that stopping ends whatever the script does.
    private async Task StopCore()
    {
        SetStatus(InstanceStatus.Stopping);
        watchers?.Cancel();
        watcher?.Dispose();
        using IDisposable supervision = Scheduler.Supervise(TimeSpan.FromSeconds(2), () => Log("Warning", "The script was interrupted because it ran without yielding while the instance was stopping"));
        if (Program is not null && Program.IsInitialized)
        {
            await StopStep("on Stop", _ => RunStopHandlers(), 10);
        }

        await StopStep("timers and services", cancellation => Entities.Stop(cancellation));
        await StopStep("child instances", _ => stopChildren(), 30);
        await StopStep("tasks", _ => Scheduler.Shutdown(TimeSpan.FromSeconds(2)), 30);
        await StopStep("the runtime library", _ =>
        {
            runtimeLibrary?.Dispose();
            return ValueTask.CompletedTask;
        });
        if (Ui is not null)
        {
            Ui.Host.Lost -= OnDisplayLost;
            await StopStep("windows", cancellation => Ui.Stop(cancellation));
        }

        if (Context is not null)
        {
            await StopStep("resources", _ => Context.Stop());
        }

        InstanceOutcome outcome;
        lock (gate)
        {
            int code = exitCode ?? (failure is null ? 0 : 1);
            outcome = new InstanceOutcome { Status = code == 0 && failure is null ? InstanceStatus.Stopped : InstanceStatus.Failed, ExitCode = code, Result = Result, Error = failure };
        }

        Entities.Dispose();
        Program?.Dispose();
        Graph.Dispose();
        foreach (IDisposable registration in registrations)
        {
            registration.Dispose();
        }

        Status = outcome.Status;
        Ended?.Invoke(outcome);
        StatusChanged?.Invoke(outcome.Status);
        completion.TrySetResult(outcome);
    }

    private async ValueTask StopStep(string name, Func<CancellationToken, ValueTask> step, int seconds = 5)
    {
        TimeSpan limit = TimeSpan.FromSeconds(seconds);
        using CancellationTokenSource expiry = new(limit);
        try
        {
            await step(expiry.Token).AsTask().WaitAsync(limit);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Log("Warning", $"Stopping {name} failed: {exception.Message}");
        }
    }

    private async ValueTask RunStopHandlers()
    {
        if (!Entities.Handlers.Has("Stop"))
        {
            return;
        }

        // Code that is running now would use up the time of the handlers, or keep them from starting at all, and a timer would start it again.
        await Entities.StopTimers();
        await Scheduler.Run(() => { }).AsTask().WaitAsync(TimeSpan.FromSeconds(4));
        TaskHandle handlers = StartTask(
            async token =>
            {
                try
                {
                    await Entities.Handlers.Run("Stop", [], token);
                }
                catch (ExitRequestedException)
                {
                }
                catch (ScriptException exception) when (exception.Error.Kind.Name != "CancelledError")
                {
                    Log("Error", exception.Message, exception.Error);
                }

                return NullValue.Instance;
            },
            "on Stop");
        try
        {
            await handlers.Wait(new CancellationTokenSource(TimeSpan.FromSeconds(2)).Token);
        }
        catch (OperationCanceledException)
        {
            Log("Warning", "The on Stop handler did not finish within two seconds");
        }
    }

    private void StartWatchers()
    {
        long? limit = Application?.MaximumMemory;
        if (limit is null)
        {
            return;
        }

        watchers = new CancellationTokenSource();
        CancellationToken token = watchers.Token;
        _ = Task.Run(async () =>
        {
            using PeriodicTimer timer = new(TimeSpan.FromSeconds(1));
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    if (services.Memory.Measure(instance) > limit && services.Memory.Measure(instance, true) > limit)
                    {
                        Log("Error", $"The instance exceeded its MaximumMemory of {limit} bytes");
                        RequestStop(1, new ErrorValue(BuiltinEnumerations.ErrorKind.Member("UserError"), $"The instance exceeded its MaximumMemory of {limit} bytes"));
                        return;
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }, token);
    }
}
