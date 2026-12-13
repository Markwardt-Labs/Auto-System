namespace Markwardt.ControlScript;

internal sealed partial class InstanceRun
{
    /// <inheritdoc />
    public async ValueTask<AnalysisResult> Analyze(IScriptProgram program, CancellationToken cancellation = default)
    {
        IAnalyzer analyzer = new IAnalyzer.Factory().Create(Registry, new FileModuleSource());
        Dictionary<string, string> overlays = program.Modules.ToDictionary(module => module.Snapshot.Path, module => module.Snapshot.Text, StringComparer.Ordinal);
        AnalysisResult result = await analyzer.Analyze(program.EntryPath, new AnalysisOptions { LibraryDirectory = services.LibraryDirectory, IncludeWarnings = false, Overlays = overlays }, cancellation);
        analysis = result;
        return result;
    }

    /// <inheritdoc />
    public async ValueTask<ApplicationDefinition?> EvaluateApplication(IScriptProgram program, CancellationToken cancellation = default)
    {
        IInstanceContext declaring = services.Host.CreateContext(identifier, Path.GetDirectoryName(program.EntryPath) ?? "/", isolated: request.Isolated);
        TaskHandle task = Scheduler.Start(
            async token =>
            {
                using IDisposable scope = services.Router.Enter(declaring);
                await program.EvaluateApplication(token);
                return NullValue.Instance;
            },
            "application");
        try
        {
            await task.Wait(cancellation);
        }
        catch (ScriptException exception)
        {
            throw new InstanceStartException(InstanceStartFailure.Diagnostics, $"The application entity failed: {exception.Message}");
        }

        return program.Application;
    }

    /// <inheritdoc />
    public IUiRuntime CreateUi(IScriptProgram program)
        => new UiRuntime(new UiRuntimeOptions
        {
            Program = program,
            Scheduler = Scheduler,
            Graph = Graph,
            Operations = Operations,
            Host = services.Hosts.Get(IsHeadless),
            Services = services.Hosts.Services,
            Context = Context,
            Notifier = services.Host.Desktop?.Notifier,
            EnterInstance = Enter,
        });

    /// <inheritdoc />
    public void UseUi(IUiRuntime ui)
    {
        if (Ui is not null)
        {
            Ui.Windows.Registry.LastWindowClosed -= OnLastWindowClosed;
        }

        Ui = ui;
        uiAccessor.Fallback = ui;
        ui.Windows.Registry.LastWindowClosed += OnLastWindowClosed;
    }

    private void BuildRegistry()
    {
        Registry = new IBuiltinRegistry.Factory().Create();
        Operations = new ValueOperations(Registry);
        new CoreLibraries(Operations, services.Clock, services.Host.Output, services.Host.PathContext).Register(Registry);
        services.Host.Libraries.Register(Registry);
        new InterpreterLibrary().Register(Registry);
        new ConcurrencyLibrary(Scheduler, Graph, new TaskCombinators(Scheduler, services.Clock)).Register(Registry);
        new UiLibrary(uiAccessor).Register(Registry);
        runtimeLibrary = new RuntimeLibrary(this);
        runtimeLibrary.Register(Registry);
        new AutomationLibrary(new AutomationHost(this, request.Test)).Register(Registry);
        foreach (Action<IBuiltinRegistry> extra in services.Options.ExtraLibraries)
        {
            extra(Registry);
        }
    }
}
