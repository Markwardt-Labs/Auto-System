namespace Markwardt.ControlScript;

/// <summary>
/// Runs the body of one <c>test</c> entity in a started sandbox and turns what happened into an outcome.
/// </summary>
internal interface ITestExecutor
{
    /// <summary>
    /// Runs the test as a task of the instance's scheduler, restarts the instance when the body asks for it, and judges the result.
    /// </summary>
    /// <param name="environment">The sandbox with a fresh instance.</param>
    /// <param name="name">The test name.</param>
    /// <param name="request">The run settings, which carry the timeouts.</param>
    /// <param name="cancellation">Cancels the test.</param>
    /// <returns>The outcome; a failing test with windows carries screenshots of them.</returns>
    ValueTask<TestOutcome> Execute(ITestEnvironment environment, string name, TestRunRequest request, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class TestExecutor : ITestExecutor
{
    private readonly Regex position = new(@"\((?<file>.+):(?<line>\d+):(?<column>\d+)\)$", RegexOptions.Compiled);

    /// <inheritdoc />
    public async ValueTask<TestOutcome> Execute(ITestEnvironment environment, string name, TestRunRequest request, CancellationToken cancellation = default)
    {
        ITestSession session = environment.Session;
        session.Begin(name);
        Stopwatch watch = Stopwatch.StartNew();
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(request.WallTimeout);
        string? message = null;
        string? kind = null;
        string? location = null;
        try
        {
            await RunBody(environment, name, limit.Token);
        }
        catch (ScriptException failure)
        {
            message = failure.Message;
            kind = failure.Error.Kind.Name;
            location = LocationOf(failure.Error);
        }
        catch (ExitRequestedException exit)
        {
            message = $"The script called Exit({exit.Code}) during the test";
            kind = "UnexpectedExit";
        }
        catch (InstanceStartException failure)
        {
            message = $"The instance failed to restart: {failure.Message}";
            kind = "StartError";
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            message = $"The test did not finish within {request.WallTimeout.TotalSeconds:0.###} seconds of real time";
            kind = "TimeoutError";
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or OperationCanceledException))
        {
            message = $"The test runner failed: {exception.Message}";
            kind = "InternalError";
        }

        IReadOnlyList<string> problems = Problems(session);
        if (problems.Count > 0)
        {
            string unhandled = $"An unhandled error occurred while the test ran: {string.Join("; ", problems)}";
            message = message is null ? unhandled : $"{message}\n{unhandled}";
            kind ??= "UnhandledError";
        }

        IReadOnlyList<string> screenshots = [];
        if (message is not null)
        {
            screenshots = await Capture(session, name, cancellation);
        }

        watch.Stop();
        return new TestOutcome
        {
            Name = name,
            Passed = message is null,
            Message = message,
            Kind = kind,
            Location = location,
            Screenshot = screenshots.Count > 0 ? screenshots[0] : null,
            Screenshots = screenshots,
            Duration = watch.Elapsed,
        };
    }

    private async ValueTask RunBody(ITestEnvironment environment, string name, CancellationToken cancellation)
    {
        ITestSession session = environment.Session;
        int next = 0;
        IScriptScope? previous = null;
        while (true)
        {
            IInstanceRun run = session.Run ?? throw ScriptException.UnsupportedError("The test instance has no run");
            TestDefinition definition = Find(run, name);
            IReadOnlyList<StatementSyntax> statements = definition.Syntax.Body.Statements;
            IScriptScope scope = definition.Scope.CreateChild();
            Carry(previous, scope);
            int index = next;
            TaskHandle handle = run.StartTask(
                async token =>
                {
                    for (; index < statements.Count; index++)
                    {
                        await run.Evaluator.Execute([statements[index]], scope, $"test {name}", token);
                    }

                    return NullValue.Instance;
                },
                $"test {name}");
            try
            {
                await handle.Wait(cancellation);
                return;
            }
            catch (Exception exception) when (cancellation.IsCancellationRequested && exception is OperationCanceledException or ScriptException { Error.Kind.Name: "CancelledError" })
            {
                handle.Cancel();
                throw new OperationCanceledException(cancellation);
            }
            catch (TestRestartException) when (session.IsRestartPending)
            {
                (bool replace, IReadOnlyDictionary<string, ScriptValue> stored) = session.TakeRestart();
                await environment.Restart(replace, stored, cancellation);
                previous = scope;
                next = index + 1;
            }
        }
    }

    private TestDefinition Find(IInstanceRun run, string name)
        => run.Program.Definitions.OfType<TestDefinition>().FirstOrDefault(test => test.Name == name && Path.GetFullPath(test.ModulePath) == Path.GetFullPath(run.File))
            ?? run.Program.Definitions.OfType<TestDefinition>().FirstOrDefault(test => test.Name == name)
            ?? throw ScriptException.NotFoundError($"The program declares no test '{name}'");

    private void Carry(IScriptScope? previous, IScriptScope scope)
    {
        if (previous is not ScriptScope old)
        {
            return;
        }

        foreach (Variable variable in old.Variables.Values)
        {
            scope.Declare(variable.Name, variable.Read(), variable.Kind, variable.Type);
        }
    }

    private IReadOnlyList<string> Problems(ITestSession session)
    {
        List<string> problems = [.. session.UnhandledErrors];
        try
        {
            foreach (IWindowInstance window in session.Run?.Ui?.Windows.Registry.Windows ?? [])
            {
                problems.AddRange(window.Errors.Select(error => $"{window.Definition.Name} {error.Source}: {error.Message}"));
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
        }

        return problems;
    }

    private string? LocationOf(ErrorValue error)
    {
        foreach (ScriptValue frame in error.StackTrace.Items)
        {
            Match match = position.Match(frame.ToText());
            if (match.Success)
            {
                return $"{match.Groups["file"].Value}:{match.Groups["line"].Value}";
            }
        }

        return null;
    }

    private async ValueTask<IReadOnlyList<string>> Capture(ITestSession session, string name, CancellationToken cancellation)
    {
        IInstanceRun? run = session.Run;
        if (run?.Ui is null)
        {
            return [];
        }

        try
        {
            UiAutomation ui = new(() => run.Ui, session.ScreenshotDirectory, new SceneQuery());
            return await ui.SaveScreenshots(Safe(name), cancellation);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return [];
        }
    }

    private string Safe(string name)
        => new([.. name.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '_')]);
}
