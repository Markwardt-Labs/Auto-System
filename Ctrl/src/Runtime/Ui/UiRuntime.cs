namespace Markwardt.ControlScript;

/// <summary>
/// The script-to-GUI layer of one instance. The instance manager creates it once the program is loaded, calls <see cref="Start"/> from a script task after the program was initialized, subscribes to <c>Windows.Registry.LastWindowClosed</c> for the keep-alive policy, and calls <see cref="Stop"/> when the instance stops.
/// </summary>
internal interface IUiRuntime : IDisposable
{
    /// <summary>
    /// Gets the windows of the instance.
    /// </summary>
    IWindowManager Windows { get; }

    /// <summary>
    /// Gets the themes and styles of the instance.
    /// </summary>
    IUiThemeService Themes { get; }

    /// <summary>
    /// Gets the window host.
    /// </summary>
    IWindowHost Host { get; }

    /// <summary>
    /// Gets the context of the instance, whose permission gate the clipboard functions consult.
    /// </summary>
    IInstanceContext Context { get; }

    /// <summary>
    /// Gets the inspection and input hooks for the command line.
    /// </summary>
    IUiInspector Inspector { get; }

    /// <summary>
    /// Gets the native dialogs.
    /// </summary>
    IUiDialogs Dialogs { get; }

    /// <summary>
    /// Gets the clipboard.
    /// </summary>
    IUiClipboard Clipboard { get; }

    /// <summary>
    /// Gets the notifier.
    /// </summary>
    INotifier Notifier { get; }

    /// <summary>
    /// Gets the reactive graph of the instance.
    /// </summary>
    IReactiveGraph Graph { get; }

    /// <summary>
    /// Gets the error sink handlers and bindings report to.
    /// </summary>
    IUiErrorSink Errors { get; }

    /// <summary>
    /// Builds the style sheet and the <c>Theme</c> global, gives the window entities their members, applies the <c>KeepAlive</c> policy, and opens the windows that are not <c>hidden</c>. Call it from a script task, after the program was initialized.
    /// </summary>
    /// <param name="cancellation">Cancels the opening.</param>
    /// <returns>A task completing when the startup windows are open.</returns>
    ValueTask Start(CancellationToken cancellation = default);

    /// <summary>
    /// Closes every window and releases the bindings of the instance.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when the windows are gone.</returns>
    ValueTask Stop(CancellationToken cancellation = default);

    /// <summary>
    /// Creates runtimes.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates the runtime of an instance.
        /// </summary>
        /// <param name="options">What it is built from.</param>
        /// <returns>The runtime.</returns>
        IUiRuntime Create(UiRuntimeOptions options);
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IUiRuntime Create(UiRuntimeOptions options)
            => new UiRuntime(options);
    }
}

/// <inheritdoc />
internal sealed class UiRuntime : IUiRuntime
{
    /// <summary>
    /// Wires the services of an instance together.
    /// </summary>
    /// <param name="options">What it is built from.</param>
    public UiRuntime(UiRuntimeOptions options)
    {
        this.options = options;
        GuiServices services = options.Services;
        IInstanceScheduler scheduler = options.Scheduler;
        Host = options.Host;
        Context = options.Context;
        TitleGuard titles = new();
        Errors = new UiErrorSink(scheduler);
        Notifier = options.Notifier ?? new MemoryNotifier();
        UiWidgetCatalog catalog = new();
        SceneValueConverter converter = new();
        ExpressionClassifier classifier = new();
        UiEventFields fields = new();
        ThemeManager manager = new(services.StyleResolver, services.FontCatalog, services.Themes);
        Themes = new UiThemeService(options.Graph, catalog, converter, classifier, manager, services.Themes, Host, Errors, new StyleComposer(catalog));
        NodeBuilder builder = new(options.Program, options.Graph, catalog, converter, classifier, Themes, services.PartCatalog, options.Operations, Errors, new ComponentRootRule(), services.Measurer);
        WindowRegistry registry = new(scheduler);
        UiEventDispatcher dispatcher = new(scheduler, Errors, options.EnterInstance);
        DeferredWindowCloser closer = new();
        UiWindowObserver.Factory observers = new(dispatcher, closer, fields, converter, services.Geometry);
        WindowManager windows = new(options.Program, scheduler, Host, new WindowInstantiator(options.Program, options.Graph, builder, titles, options.InstanceLabel, options.Limits), dispatcher, registry, Themes, observers, new PlatformWindowOptionsFactory(options.ApprovalPending), Errors, options.Graph);
        closer.Target = windows;
        Windows = windows;
        Dialogs = new UiDialogs(Host, registry, titles);
        Clipboard = new UiClipboard(Host);
        Inspector = new UiInspector(Host, registry, scheduler, services.Inspector, services.Query, services.Offscreen, dispatcher, fields);
        Themes.Attach(options.Program);
        Themes.Changed += OnThemeChanged;
    }

    private readonly UiRuntimeOptions options;

    /// <inheritdoc />
    public IWindowManager Windows { get; }

    /// <inheritdoc />
    public IUiThemeService Themes { get; }

    /// <inheritdoc />
    public IWindowHost Host { get; }

    /// <inheritdoc />
    public IInstanceContext Context { get; }

    /// <inheritdoc />
    public IUiInspector Inspector { get; }

    /// <inheritdoc />
    public IUiDialogs Dialogs { get; }

    /// <inheritdoc />
    public IUiClipboard Clipboard { get; }

    /// <inheritdoc />
    public INotifier Notifier { get; }

    /// <inheritdoc />
    public IUiErrorSink Errors { get; }

    /// <inheritdoc />
    public IReactiveGraph Graph => options.Graph;

    /// <inheritdoc />
    public async ValueTask Start(CancellationToken cancellation = default)
    {
        Themes.Initialize();
        Windows.Registry.KeepAlive = options.Program.Application?.KeepAlive ?? false;
        Windows.AttachEntities();
        await Windows.OpenStartupWindows(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask Stop(CancellationToken cancellation = default)
    {
        await Windows.CloseAll(cancellation);
        await options.Scheduler.Run(Dispose, CancellationToken.None);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Themes.Changed -= OnThemeChanged;
        Windows.Dispose();
        Themes.Dispose();
    }

    private void OnThemeChanged()
    {
        foreach (WindowView view in Host.Views.Where(candidate => ReferenceEquals(candidate.Themes, Themes)))
        {
            view.Controller.Theme = Themes.Active;
            view.Controller.Invalidate();
        }
    }
}
