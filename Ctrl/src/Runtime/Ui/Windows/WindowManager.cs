namespace Markwardt.ControlScript;

/// <summary>
/// Opens and closes the windows of an instance: instantiates a window definition, shows it on the host, runs its <c>Open</c> and <c>Close</c> handlers, keeps the registry, and makes window entities answer <c>MainWindow.Close()</c> and <c>Editor.Open(card)</c>.
/// </summary>
internal interface IWindowManager : IWindowCloser, IDisposable
{
    /// <summary>
    /// Gets the open windows and the keep-alive policy event.
    /// </summary>
    IWindowRegistry Registry { get; }

    /// <summary>
    /// Opens a window. Must be called from a script task.
    /// </summary>
    /// <param name="definition">The window definition.</param>
    /// <param name="arguments">The arguments for its parameters.</param>
    /// <param name="cancellation">Cancels the open.</param>
    /// <returns>The handle of the new window.</returns>
    ValueTask<WindowHandle> Open(WindowDefinition definition, CallArguments arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Opens a window as <see cref="Open"/> does, waits until it closes and yields its result. Cancelling the wait closes the window it opened.
    /// </summary>
    /// <param name="definition">The definition of a <c>hidden</c> window.</param>
    /// <param name="arguments">The arguments for its parameters.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The result passed to <c>Close</c>, or <see langword="null" />.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> inside a binding, a <c>CancelledError</c> when the wait is cancelled, or the error of building the window.</exception>
    ValueTask<ScriptValue> Ask(WindowDefinition definition, CallArguments arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Opens every window that is not <c>hidden</c>, as an instance does when it starts.
    /// </summary>
    /// <param name="cancellation">Cancels the opening.</param>
    /// <returns>A task completing when the windows are open.</returns>
    ValueTask OpenStartupWindows(CancellationToken cancellation = default);

    /// <summary>
    /// Gives every window entity of the program its members.
    /// </summary>
    void AttachEntities();

    /// <summary>
    /// Closes every window without running <c>Close</c> handlers, as stopping the instance does.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the windows are gone.</returns>
    ValueTask CloseAll(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class WindowManager : IWindowManager
{
    /// <summary>
    /// Creates a manager.
    /// </summary>
    /// <param name="program">The program whose windows it opens.</param>
    /// <param name="scheduler">The scheduler of the instance.</param>
    /// <param name="host">The window host.</param>
    /// <param name="instantiator">Builds windows.</param>
    /// <param name="dispatcher">Raises window events.</param>
    /// <param name="registry">The open windows.</param>
    /// <param name="themes">The theme service.</param>
    /// <param name="observers">Creates the observers of windows.</param>
    /// <param name="options">Derives platform window settings.</param>
    /// <param name="errors">Receives errors of startup windows.</param>
    /// <param name="graph">Refuses to ask inside a binding.</param>
    public WindowManager(IScriptProgram program, IInstanceScheduler scheduler, IWindowHost host, IWindowInstantiator instantiator, IUiEventDispatcher dispatcher, IWindowRegistry registry, IUiThemeService themes, UiWindowObserver.IFactory observers, IPlatformWindowOptionsFactory options, IUiErrorSink errors, IReactiveGraph graph)
    {
        this.graph = graph;
        this.program = program;
        this.scheduler = scheduler;
        this.host = host;
        this.instantiator = instantiator;
        this.dispatcher = dispatcher;
        this.themes = themes;
        this.observers = observers;
        this.options = options;
        this.errors = errors;
        Registry = registry;
        host.ViewClosed += OnViewClosed;
    }

    private readonly IScriptProgram program;
    private readonly IInstanceScheduler scheduler;
    private readonly IWindowHost host;
    private readonly IWindowInstantiator instantiator;
    private readonly IUiEventDispatcher dispatcher;
    private readonly IUiThemeService themes;
    private readonly UiWindowObserver.IFactory observers;
    private readonly IPlatformWindowOptionsFactory options;
    private readonly IUiErrorSink errors;
    private readonly IReactiveGraph graph;
    private int counter;

    /// <inheritdoc />
    public IWindowRegistry Registry { get; }

    /// <inheritdoc />
    public async ValueTask<WindowHandle> Open(WindowDefinition definition, CallArguments arguments, CancellationToken cancellation = default)
    {
        IWindowInstance window = await instantiator.Instantiate(definition, arguments, Interlocked.Increment(ref counter), this, cancellation);
        window.Parent = ResolveParent(window);
        Registry.Add(window);
        try
        {
            window.Updates.IsAttached = true;
            WindowView view = await host.Open(window, scheduler, observers.Create(window), themes, options.Create(window, window.Parent?.Surface?.Platform), cancellation);
            view.ApprovalPending = () => options.IsApprovalPending;
            window.Surface = view;
        }
        catch
        {
            Finish(window, null);
            throw;
        }

        dispatcher.Raise(window, window.Root, "Open", []);
        return window.Handle;
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Ask(WindowDefinition definition, CallArguments arguments, CancellationToken cancellation = default)
    {
        graph.EnsureMaySuspend($"{definition.Name}.Ask");
        if (cancellation.IsCancellationRequested)
        {
            throw ScriptException.CancelledError("The task was cancelled");
        }

        WindowHandle handle = await Open(definition, arguments, CancellationToken.None);
        try
        {
            return await handle.Window.Wait(cancellation);
        }
        catch (ScriptException) when (cancellation.IsCancellationRequested)
        {
            await Close(handle.Window, null, true, CancellationToken.None);
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask OpenStartupWindows(CancellationToken cancellation = default)
    {
        foreach (WindowDefinition definition in program.Definitions.OfType<WindowDefinition>().Where(candidate => !candidate.Syntax.IsHidden))
        {
            try
            {
                await Open(definition, CallArguments.Empty, cancellation);
            }
            catch (ScriptException exception)
            {
                errors.Report($"open window {definition.Name}", exception);
            }
        }
    }

    /// <inheritdoc />
    public void AttachEntities()
    {
        foreach (WindowDefinition definition in program.Definitions.OfType<WindowDefinition>())
        {
            if (definition.Scope.FindLocal(definition.Name)?.Read() is EntityValue entity)
            {
                entity.Members = new WindowEntityMembers(definition, this, Registry);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask<bool> Close(IWindowInstance window, ScriptValue? result, bool force = false, CancellationToken cancellation = default)
    {
        if (!window.IsOpen)
        {
            return true;
        }

        if (!force)
        {
            UiEvent closing = await dispatcher.RaiseAndWait(window, "Close", [], cancellation);
            if (closing.IsCancelled)
            {
                return false;
            }
        }

        if (window.Surface is not null)
        {
            await window.Surface.Destroy();
        }

        // Closing disposes bindings, which only the scheduler may touch, and callers such as stopping the instance are not on it.
        await scheduler.Run(() => Finish(window, result), CancellationToken.None);
        return true;
    }

    /// <inheritdoc />
    public async ValueTask CloseAll(CancellationToken cancellation = default)
    {
        foreach (IWindowInstance window in Registry.Windows)
        {
            await Close(window, null, true, cancellation);
        }
    }

    /// <inheritdoc />
    public void Dispose()
        => host.ViewClosed -= OnViewClosed;

    private IWindowInstance? ResolveParent(IWindowInstance window)
        => window.Values.GetValueOrDefault("Parent") switch
        {
            WindowHandle handle => handle.Window,
            EntityValue { Definition: WindowDefinition parent } => Registry.Windows.LastOrDefault(candidate => ReferenceEquals(candidate.Definition, parent)),
            _ => null,
        };

    private void Finish(IWindowInstance window, ScriptValue? result)
    {
        Registry.Remove(window);
        window.Complete(result);
    }

    private void OnViewClosed(WindowView view)
    {
        if (Registry.Windows.Contains(view.Window))
        {
            scheduler.Post(() => Finish(view.Window, null));
        }
    }
}
