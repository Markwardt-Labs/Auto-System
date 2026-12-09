namespace Markwardt.ControlScript;

/// <summary>
/// The state of one running test that the instance layer and the <c>Automation</c> library share with the runner: its clock, folders, the current run and what a restart asked for.
/// </summary>
internal interface ITestSession
{
    /// <summary>
    /// Gets the name of the test that runs, or an empty text before one begins.
    /// </summary>
    string TestName { get; }

    /// <summary>
    /// Gets whether the test may reach the real machine (<c>ctrl test --live</c>).
    /// </summary>
    bool IsLive { get; }

    /// <summary>
    /// Gets the virtual clock the instance runs on.
    /// </summary>
    IVirtualClock Clock { get; }

    /// <summary>
    /// Gets the most virtual time the test may move.
    /// </summary>
    TimeSpan VirtualBudget { get; }

    /// <summary>
    /// Gets the folder that receives screenshots.
    /// </summary>
    string ScreenshotDirectory { get; }

    /// <summary>
    /// Gets the run the instance currently has, or <see langword="null" /> before it exists.
    /// </summary>
    IInstanceRun? Run { get; }

    /// <summary>
    /// Gets the unhandled errors that tasks of the instance reported while the test ran.
    /// </summary>
    IReadOnlyList<string> UnhandledErrors { get; }

    /// <summary>
    /// Gets whether a restart was requested and not yet taken.
    /// </summary>
    bool IsRestartPending { get; }

    /// <summary>
    /// Names the test that runs next.
    /// </summary>
    /// <param name="name">The test name.</param>
    void Begin(string name);

    /// <summary>
    /// Connects a new run of the instance to the session: the run becomes the current one and the clock settles on its scheduler.
    /// </summary>
    /// <param name="run">The run.</param>
    void Attach(IInstanceRun run);

    /// <summary>
    /// Asks the runner to restart the instance once the test body unwinds.
    /// </summary>
    /// <param name="stored">The saved values the new instance starts with, or <see langword="null" /> to keep what the previous run saved.</param>
    void RequestRestart(IReadOnlyDictionary<string, ScriptValue>? stored);

    /// <summary>
    /// Takes the pending restart request.
    /// </summary>
    /// <returns>Whether stored values replace the saved ones, and those values.</returns>
    (bool Replace, IReadOnlyDictionary<string, ScriptValue> Stored) TakeRestart();
}

/// <inheritdoc />
/// <param name="clock">The virtual clock.</param>
/// <param name="screenshotDirectory">The folder for screenshots.</param>
/// <param name="isLive">Whether the test may reach the real machine.</param>
/// <param name="virtualBudget">The most virtual time the test may move.</param>
internal sealed class TestSession(IVirtualClock clock, string screenshotDirectory, bool isLive, TimeSpan virtualBudget) : ITestSession
{
    private readonly List<string> unhandled = [];
    private readonly Lock gate = new();
    private bool restartPending;
    private IReadOnlyDictionary<string, ScriptValue>? stored;

    /// <inheritdoc />
    public string TestName { get; private set; } = string.Empty;

    /// <inheritdoc />
    public bool IsLive { get; } = isLive;

    /// <inheritdoc />
    public IVirtualClock Clock { get; } = clock;

    /// <inheritdoc />
    public TimeSpan VirtualBudget { get; } = virtualBudget;

    /// <inheritdoc />
    public string ScreenshotDirectory { get; } = screenshotDirectory;

    /// <inheritdoc />
    public IInstanceRun? Run { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<string> UnhandledErrors
    {
        get
        {
            lock (gate)
            {
                return [.. unhandled];
            }
        }
    }

    /// <inheritdoc />
    public bool IsRestartPending
    {
        get
        {
            lock (gate)
            {
                return restartPending;
            }
        }
    }

    /// <inheritdoc />
    public void Begin(string name)
        => TestName = name;

    /// <inheritdoc />
    public void Attach(IInstanceRun run)
    {
        Run = run;
        Clock.Settlement = run.Scheduler;
        run.Scheduler.Failed += OnFailed;
    }

    /// <inheritdoc />
    public void RequestRestart(IReadOnlyDictionary<string, ScriptValue>? values)
    {
        lock (gate)
        {
            restartPending = true;
            stored = values;
        }
    }

    /// <inheritdoc />
    public (bool Replace, IReadOnlyDictionary<string, ScriptValue> Stored) TakeRestart()
    {
        lock (gate)
        {
            IReadOnlyDictionary<string, ScriptValue>? values = stored;
            restartPending = false;
            stored = null;
            return (values is not null, values ?? new Dictionary<string, ScriptValue>());
        }
    }

    private void OnFailed(TaskFailure failure)
    {
        if (failure.Name == $"test {TestName}" || failure.Error is OperationCanceledException or ExitRequestedException or TestRestartException || failure.Error is ScriptException { Error.Kind.Name: "CancelledError" })
        {
            return;
        }

        string message = failure.Error is ScriptException script ? $"{script.Error.Kind.Name}: {script.Message}" : failure.Error.Message;
        lock (gate)
        {
            unhandled.Add($"{failure.Name}: {message}");
        }
    }
}
