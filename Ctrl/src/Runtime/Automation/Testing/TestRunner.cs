namespace Markwardt.ControlScript;

/// <summary>
/// Runs the <c>test</c> entities of a file, each in a fresh headless instance with a virtual clock, its own saved states and data store, and the machine out of reach.
/// </summary>
internal interface ITestRunner
{
    /// <summary>
    /// Runs the tests that match the request.
    /// </summary>
    /// <param name="request">What to run.</param>
    /// <param name="cancellation">Stops the run.</param>
    /// <returns>One outcome per test that ran.</returns>
    /// <exception cref="InstanceStartException">The file is missing or has errors, or its first instance failed to start.</exception>
    /// <exception cref="ScriptException">A <c>NotFoundError</c> when a filter matches no test.</exception>
    ValueTask<TestReport> Run(TestRunRequest request, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="environments">Creates the sandbox of a test.</param>
/// <param name="executor">Runs a test body in a sandbox.</param>
internal sealed class TestRunner(ITestEnvironmentFactory environments, ITestExecutor executor) : ITestRunner
{
    /// <inheritdoc />
    public async ValueTask<TestReport> Run(TestRunRequest request, CancellationToken cancellation = default)
    {
        Stopwatch watch = Stopwatch.StartNew();
        string file = Path.GetFullPath(request.File);
        TestRunRequest resolved = request with { File = file };
        List<TestOutcome> results = [];
        ITestEnvironment? environment = await environments.Create(resolved, cancellation);
        try
        {
            IReadOnlyList<string> all = EntryTests(environment.Instance, file);
            IReadOnlyList<string> exact = [.. all.Where(name => name.Equals(request.Filter, StringComparison.Ordinal))];
            IReadOnlyList<string> names = exact.Count > 0 ? exact : [.. all.Where(name => Matches(request.Filter, name))];
            if (request.Filter is not null && names.Count == 0 && all.Count > 0)
            {
                throw ScriptException.NotFoundError($"No test matches '{request.Filter}'. The tests are: {string.Join(", ", all)}");
            }

            foreach (string name in names)
            {
                if (environment is null)
                {
                    try
                    {
                        environment = await environments.Create(resolved, cancellation);
                    }
                    catch (InstanceStartException failure) when (failure.Failure == InstanceStartFailure.Failed)
                    {
                        results.Add(new TestOutcome { Name = name, Passed = false, Kind = "StartError", Message = $"The instance failed to start: {failure.Message}", Location = file });
                        continue;
                    }
                }

                results.Add(await executor.Execute(environment, name, resolved, cancellation));
                await environment.DisposeAsync();
                environment = null;
            }
        }
        finally
        {
            if (environment is not null)
            {
                await environment.DisposeAsync();
            }
        }

        return new TestReport { File = file, Results = results, Duration = watch.Elapsed };
    }

    private IReadOnlyList<string> EntryTests(IInstance instance, string file)
    {
        IReadOnlyList<TestDefinition> tests = instance.Tests;
        string resolved = Path.GetFullPath(instance.File);
        IReadOnlyList<TestDefinition> own = [.. tests.Where(test => Path.GetFullPath(test.ModulePath) == resolved || Path.GetFullPath(test.ModulePath) == file)];
        return [.. (own.Count > 0 ? own : tests).Select(test => test.Name).Distinct(StringComparer.Ordinal)];
    }

    private bool Matches(string? filter, string name)
    {
        if (string.IsNullOrEmpty(filter))
        {
            return true;
        }

        if (!filter.Contains('*', StringComparison.Ordinal))
        {
            return name.Contains(filter, StringComparison.OrdinalIgnoreCase);
        }

        string pattern = "^" + Regex.Escape(filter).Replace("\\*", ".*", StringComparison.Ordinal) + "$";
        return Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}

/// <summary>
/// Creates the test runner with its real sandbox factory.
/// </summary>
internal sealed class TestRunnerFactory
{
    /// <summary>
    /// Creates a runner that renders every window offscreen on a window host of its own.
    /// </summary>
    /// <param name="hosts">The window hosts the sandboxes share; the caller keeps ownership.</param>
    /// <param name="screenshots">The default folder for failure screenshots.</param>
    /// <returns>The runner.</returns>
    public ITestRunner Create(IWindowHostProvider hosts, string screenshots)
        => new TestRunner(new TestEnvironmentFactory(hosts, screenshots), new TestExecutor());
}
