namespace Markwardt.ControlScript;

/// <summary>
/// Applies a changed file to a running instance: parses and analyzes the new version first and swaps it in only when it is valid and trusted, keeping states by name, entities by kind and name, and windows open.
/// </summary>
internal interface IReloader
{
    /// <summary>
    /// Reloads the entry file and everything it imports from disk.
    /// </summary>
    /// <param name="cancellation">Cancels the reload.</param>
    /// <returns>The report. A rejected reload leaves the running version untouched and says why.</returns>
    ValueTask<ReloadReport> Reload(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="target">The instance to reload.</param>
/// <param name="trust">The trust evaluator.</param>
internal sealed class Reloader(IReloadTarget target, ITrustEvaluator trust) : IReloader
{
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <inheritdoc />
    public async ValueTask<ReloadReport> Reload(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            return await Apply(cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    private ReloadReport Rejected(string reason, IReadOnlyList<Diagnostic>? diagnostics = null, bool waiting = false)
    {
        target.Log("Warning", $"Reload rejected: {reason}");
        return new ReloadReport { Applied = false, RejectedReason = reason, Diagnostics = diagnostics ?? [], WaitingForApproval = waiting };
    }

    private async ValueTask<ReloadReport> Apply(CancellationToken cancellation = default)
    {
        ReloadHandoff handoff = new();
        handoff.Remember(target.Program);
        IScriptProgram next;
        try
        {
            next = await target.Loader.Load(target.File, target.LoadOptions with { Handoff = handoff }, cancellation);
        }
        catch (ProgramLoadException exception)
        {
            return Rejected(exception.Message, exception.Diagnostics);
        }

        AnalysisResult analysis = await target.Analyze(next, cancellation);
        if (analysis.HasErrors)
        {
            next.Dispose();
            List<Diagnostic> errors = [.. analysis.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];
            return Rejected($"The new version has {errors.Count} error{(errors.Count == 1 ? string.Empty : "s")}: {errors[0]}", errors);
        }

        ApplicationDefinition? application;
        try
        {
            application = await target.EvaluateApplication(next, cancellation);
        }
        catch (InstanceStartException exception)
        {
            next.Dispose();
            return Rejected(exception.Message);
        }

        string? approval = await CheckApproval(next, application, analysis, cancellation);
        if (approval is not null)
        {
            next.Dispose();
            return Rejected(approval, null, target.NeverApproves);
        }

        return await Swap(next, handoff, application, cancellation);
    }

    private async ValueTask<string?> CheckApproval(IScriptProgram next, ApplicationDefinition? application, AnalysisResult analysis, CancellationToken cancellation = default)
    {
        IReadOnlyList<string>? declared = application?.Permissions?.Select(member => member.Name).ToList();
        TrustDecision decision = trust.Evaluate([.. next.Modules.Select(module => module.Snapshot)], declared, new HashSet<string>());
        List<string> reasons = [];
        if (decision.NeedsApproval)
        {
            reasons.Add(decision.Reason);
        }

        if (Widens(target.Grant.Permissions, declared))
        {
            reasons.Add(declared is null ? "The new version leaves Permissions out, which asks for everything" : "The new version declares more permissions than the running one");
        }

        string? reason = reasons.Count == 0 ? null : string.Join("; ", reasons);
        if (reason is null)
        {
            return null;
        }

        if (target.NeverApproves)
        {
            return $"{reason}; a headless runtime never approves anything by itself";
        }

        return await target.RequestApproval(decision, declared, reason, true, cancellation) ? null : $"{reason}; approval was declined and the running version stays active";
    }

    private bool Widens(IReadOnlySet<string>? running, IReadOnlyList<string>? declared)
        => running is not null && (declared is null || declared.Any(permission => !running.Contains(permission)));

    private async ValueTask<ReloadReport> Swap(IScriptProgram next, ReloadHandoff handoff, ApplicationDefinition? application, CancellationToken cancellation = default)
    {
        IScriptProgram previous = target.Program;
        IUiRuntime previousUi = target.Ui!;
        IReadOnlyList<IWindowInstance> windows = previousUi.Windows.Registry.Windows;
        List<string> rebuilt = [];
        Exception? failure = null;
        TaskHandle task = target.StartTask(
            async token =>
            {
                handoff.Prepare(previous, windows, next);
                try
                {
                    await next.Initialize(token);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failure = exception;
                    next.Dispose();
                    return NullValue.Instance;
                }

                previous.Dispose();
                target.Program = next;
                target.Application = application;
                await target.Entities.Swap(next, token);
                IUiRuntime ui = target.CreateUi(next);
                await RebuildWindows(ui, previousUi.Themes.Chosen, previous, next, windows, handoff, rebuilt, token);
                handoff.Finish();
                handoff.Complete();
                target.UseUi(ui);
                await previousUi.Stop(token);

                // Only now, so that nothing of the earlier windows reads the new declarations.
                handoff.Supersede(previous, next);
                await target.Entities.Handlers.Run("Reload", [], token);
                return NullValue.Instance;
            },
            "reload");
        try
        {
            await task.Wait(cancellation);
        }
        catch (ScriptException exception)
        {
            return Rejected($"Applying the new version failed: {exception.Message}");
        }

        if (failure is not null)
        {
            return Rejected($"The new version failed to start and the running version stays active: {failure.Message}");
        }

        ReloadReport report = BuildReport(previous, next, handoff, rebuilt);
        target.Log("Information", $"Reloaded {Path.GetFileName(target.File)}: {report.StatesKept.Count} states kept, {report.StatesReset.Count} reset, {report.WindowsRebuilt.Count} windows rebuilt");
        foreach (string warning in report.Warnings)
        {
            target.Log("Warning", warning);
        }

        return report;
    }

    // on Start, which usually chooses the theme, does not run again, so the choice is carried over to the theme of the same name.
    private void KeepTheme(IUiRuntime ui, ScriptValue chosen, IScriptProgram next)
    {
        if (chosen is EntityValue { Definition: ThemeDefinition earlier })
        {
            if (next.Definitions.OfType<ThemeDefinition>().FirstOrDefault(candidate => candidate.Name == earlier.Name && candidate.ModulePath == earlier.ModulePath) is not { } later)
            {
                target.Log("Warning", $"The theme '{earlier.Name}' is no longer declared");
                return;
            }

            chosen = new EntityValue(later);
        }

        try
        {
            ui.Themes.SetTheme(chosen);
        }
        catch (ScriptException exception)
        {
            target.ReportError("theme", exception);
        }
    }

    private async ValueTask RebuildWindows(IUiRuntime ui, ScriptValue theme, IScriptProgram previous, IScriptProgram next, IReadOnlyList<IWindowInstance> windows, ReloadHandoff handoff, List<string> rebuilt, CancellationToken cancellation = default)
    {
        ui.Themes.Initialize();
        KeepTheme(ui, theme, next);
        ui.Windows.Registry.KeepAlive = next.Application?.KeepAlive ?? false;
        ui.Windows.AttachEntities();
        HashSet<string> open = [];
        foreach (IWindowInstance window in windows)
        {
            open.Add(window.Definition.Name);
            WindowDefinition? definition = next.Definitions.OfType<WindowDefinition>().FirstOrDefault(candidate => candidate.Name == window.Definition.Name);
            if (definition is null)
            {
                continue;
            }

            List<KeyValuePair<string, ScriptValue>> arguments = [];
            foreach (ParameterSyntax parameter in definition.Syntax.Parameters)
            {
                if (window.Scope.FindLocal(parameter.Name) is { IsInitialized: true } variable)
                {
                    arguments.Add(new(parameter.Name, handoff.Upgrade(variable.Read())));
                }
            }

            string? focused = window.Surface is WindowView view ? view.Controller.Focused?.Name : null;
            handoff.CurrentWindow = definition.Name;
            WindowHandle handle;
            try
            {
                handle = await ui.Windows.Open(definition, new CallArguments { Named = arguments }, cancellation);
            }
            finally
            {
                handoff.CurrentWindow = null;
            }

            rebuilt.Add(definition.Name);
            IWindowInstance created = handle.Window;
            created.Adopt(window);
            await Restore(ui, created, window, focused);
        }

        foreach (WindowDefinition definition in next.Definitions.OfType<WindowDefinition>().Where(candidate => !candidate.Syntax.IsHidden && !open.Contains(candidate.Name) && !previous.Definitions.OfType<WindowDefinition>().Any(old => old.Name == candidate.Name)))
        {
            try
            {
                await ui.Windows.Open(definition, CallArguments.Empty, cancellation);
            }
            catch (ScriptException exception)
            {
                target.ReportError($"open window {definition.Name}", exception);
            }
        }
    }

    private async ValueTask Restore(IUiRuntime ui, IWindowInstance created, IWindowInstance old, string? focused)
    {
        if (created.Surface is WindowView fresh && old.Surface is WindowView previous)
        {
            int width = previous.Width;
            int height = previous.Height;
            await ui.Host.Invoke(() => fresh.Platform.SetSize(width, height));
            if (focused is not null && created.Names.Find(focused).FirstOrDefault() is SceneNode node)
            {
                fresh.FocusNode(node);
            }
        }
    }

    private ReloadReport BuildReport(IScriptProgram previous, IScriptProgram next, ReloadHandoff handoff, List<string> rebuilt)
    {
        HashSet<string> before = [.. Entities(previous)];
        HashSet<string> after = [.. Entities(next)];
        List<string> changed = [];
        foreach (FunctionDefinition function in next.Definitions.OfType<FunctionDefinition>())
        {
            FunctionDefinition? old = previous.Definitions.OfType<FunctionDefinition>().FirstOrDefault(candidate => candidate.Name == function.Name && candidate.ModulePath == function.ModulePath);
            if (old is not null && Text(previous, old) != Text(next, function))
            {
                changed.Add(function.Name);
            }
        }

        return new ReloadReport
        {
            Applied = true,
            EntitiesAdded = [.. after.Except(before).Order(StringComparer.Ordinal)],
            EntitiesRemoved = [.. before.Except(after).Order(StringComparer.Ordinal)],
            StatesKept = handoff.Kept,
            StatesNew = handoff.New,
            StatesDropped = handoff.Dropped,
            StatesReset = handoff.Resets,
            FunctionsChanged = changed,
            WindowsRebuilt = rebuilt,
            Warnings = handoff.Warnings,
        };
    }

    private IEnumerable<string> Entities(IScriptProgram program)
        => program.Definitions.Where(definition => definition is WindowDefinition or ComponentDefinition or TimerDefinition or ServiceDefinition or TrayDefinition or TestDefinition or FunctionDefinition or RecordDefinition or EnumerationDefinition).Select(definition => $"{definition.KindName} {definition.Name}");

    private string Text(IScriptProgram program, Definition definition)
    {
        IScriptModule module = program.Modules.First(candidate => candidate.Snapshot.Path == definition.ModulePath);
        string text = module.Snapshot.Text;
        int start = definition.Span.Start.Offset;
        int end = module.Syntax.Statements.Select(statement => statement.Span.Start.Offset).Where(offset => offset > start).DefaultIfEmpty(text.Length).Min();
        return start >= 0 && end <= text.Length && end >= start ? text[start..end].TrimEnd() : string.Empty;
    }
}
