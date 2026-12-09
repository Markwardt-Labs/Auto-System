namespace Markwardt.ControlScript;

/// <summary>
/// What the <c>Automation</c> namespace of one run reaches: the services that drive the windows, the clock and the stubs, which exist only in a run started by the test runner.
/// </summary>
internal interface IAutomationHost
{
    /// <summary>
    /// Gets whether the run belongs to a test, the only place <c>Automation</c> works.
    /// </summary>
    bool IsTest { get; }

    /// <summary>
    /// Gets the services that drive the windows.
    /// </summary>
    /// <exception cref="ScriptException">An <c>UnsupportedError</c> when the run is not a test.</exception>
    IUiAutomation Ui { get; }

    /// <summary>
    /// Gets the services that control time.
    /// </summary>
    /// <exception cref="ScriptException">An <c>UnsupportedError</c> when the run is not a test.</exception>
    ITimeAutomation Time { get; }

    /// <summary>
    /// Gets the stubs of the run.
    /// </summary>
    /// <exception cref="ScriptException">An <c>UnsupportedError</c> when the run is not a test.</exception>
    IStubService Stubs { get; }

    /// <summary>
    /// Gets the session of the test.
    /// </summary>
    /// <exception cref="ScriptException">An <c>UnsupportedError</c> when the run is not a test.</exception>
    ITestSession Session { get; }
}

/// <inheritdoc />
internal sealed class AutomationHost : IAutomationHost
{
    /// <summary>
    /// Creates the host of one run, attaching the run to the session of its test when it has one.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="test">The session of the test the run belongs to, or <see langword="null" /> for a run that is not a test.</param>
    public AutomationHost(IInstanceRun run, ITestSession? test)
    {
        if (test is null)
        {
            return;
        }

        test.Attach(run);
        stubs = new StubService(() => run.Program?.Evaluator);
        ui = new UiAutomation(() => run.Ui, test.ScreenshotDirectory, new SceneQuery());
        time = new TimeAutomation(test.Clock, () => run.Scheduler, () => run.Ui, test.VirtualBudget, TimeSpan.FromMilliseconds(5));
        session = test;
    }

    private readonly IStubService? stubs;
    private readonly IUiAutomation? ui;
    private readonly ITimeAutomation? time;
    private readonly ITestSession? session;

    /// <inheritdoc />
    public bool IsTest => session is not null;

    /// <inheritdoc />
    public IUiAutomation Ui => ui ?? throw NotATest();

    /// <inheritdoc />
    public ITimeAutomation Time => time ?? throw NotATest();

    /// <inheritdoc />
    public IStubService Stubs => stubs ?? throw NotATest();

    /// <inheritdoc />
    public ITestSession Session => session ?? throw NotATest();

    private ScriptException NotATest()
        => ScriptException.UnsupportedError("Automation works only in test entities run by ctrl test");
}
