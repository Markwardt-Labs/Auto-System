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
        PermissionGrant none = new() { Permissions = new HashSet<string>() };
        IInstanceContext locked = services.Host.CreateContext(identifier, Path.GetDirectoryName(program.EntryPath) ?? "/", none);
        TaskHandle task = Scheduler.Start(
            async token =>
            {
                using IDisposable scope = services.Router.Enter(locked);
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
            InstanceLabel = isSystem ? null : $"{instance.Name}  {program.EntryPath}",
            ApprovalPending = () => services.Manager.Instances.Any(candidate => candidate.ApprovalPending),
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

    /// <inheritdoc />
    public async ValueTask<bool> RequestApproval(TrustDecision decision, string reason, bool isReload, CancellationToken cancellation = default)
    {
        IReadOnlyList<string>? declared = Program.Application?.Permissions?.Select(member => member.Name).ToList();
        if (services.Options.Headless)
        {
            return false;
        }

        ApprovalPending = true;
        StatusChanged?.Invoke(Status);
        try
        {
            ApprovalRequest approval = new()
            {
                File = File,
                Modules = decision.Modules,
                Declared = declared,
                Needed = analysis?.Permissions.Required ?? [],
                HostCalls = [.. (analysis?.Permissions.Needs ?? []).Select(need => $"{need.Permission}: {need.Source}")],
                Requested = [.. decision.Extra.Order(StringComparer.Ordinal)],
                Reason = reason,
                IsReload = isReload,
            };
            bool approved = await services.Approval.Ask(approval, cancellation);
            if (approved)
            {
                await services.Trust.Approve(decision, File, cancellation);
            }

            return approved;
        }
        finally
        {
            ApprovalPending = false;
            StatusChanged?.Invoke(Status);
        }
    }

    private async ValueTask Ask(TrustDecision decision, IReadOnlyList<string>? declared, IReadOnlySet<string> requested, CancellationToken cancellation = default)
    {
        if (services.Options.Headless)
        {
            throw new InstanceStartException(InstanceStartFailure.ApprovalDeclined, $"{File} is not trusted and a headless runtime never approves anything by itself ({decision.Reason})");
        }

        if (!await RequestApproval(decision, decision.Reason, false, cancellation))
        {
            throw new InstanceStartException(InstanceStartFailure.ApprovalDeclined, $"Approval of {File} was declined");
        }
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
