namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class RunnerIntegrationTests : IAsyncLifetime
{
    private readonly AutomationHarness harness = new();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await harness.DisposeAsync();

    private async Task<TestOutcome> Single(string source, bool live = false, TimeSpan? timeout = null)
    {
        TestReport report = await harness.RunSource(source, live: live, timeout: timeout);
        return Assert.Single(report.Results);
    }

    [Fact]
    public async Task AFileWithoutTestsReportsNothing()
    {
        TestReport report = await harness.RunSource("state count = 0\n");

        Assert.Empty(report.Results);
        Assert.True(report.Passed);
    }

    [Fact]
    public async Task AMissingFileThrowsNotFound()
    {
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await harness.Run(harness.Folder.Combine("missing.ctrl")));

        Assert.Equal(InstanceStartFailure.NotFound, failure.Failure);
    }

    [Fact]
    public async Task AFileWithErrorsThrowsItsDiagnostics()
    {
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await harness.RunSource("state x = \ntest A\n  Assert(true)\n"));

        Assert.Equal(InstanceStartFailure.Diagnostics, failure.Failure);
    }

    [Fact]
    public async Task APassingTestPasses()
    {
        TestOutcome outcome = await Single("test A\n  Assert(true)\n");

        Assert.True(outcome.Passed);
        Assert.Equal("A", outcome.Name);
    }

    [Fact]
    public async Task AFailingAssertionReportsMessageKindAndLocation()
    {
        string file = harness.Write("fail.ctrl", "state count = 0\n\ntest Fails\n  count = 1\n  AssertEqual(2, count)\n");

        TestReport report = await harness.Run(file);

        TestOutcome outcome = Assert.Single(report.Results);
        Assert.False(outcome.Passed);
        Assert.Equal("AssertionError", outcome.Kind);
        Assert.Contains("expected: 2", outcome.Message);
        Assert.Contains("actual:   1", outcome.Message);
        Assert.Equal($"{file}:5", outcome.Location);
    }

    [Fact]
    public async Task ALaterFailureDoesNotStopTheOtherTests()
    {
        TestReport report = await harness.RunSource("test A\n  Assert(false)\n\ntest B\n  Assert(true)\n\ntest C\n  Assert(false, \"c failed\")\n");

        Assert.Equal([false, true, false], report.Results.Select(result => result.Passed));
        Assert.Equal(2, report.Failed);
        Assert.Contains("c failed", report.Results[2].Message);
    }

    [Fact]
    public async Task AFailingTestWithWindowsSavesAScreenshotOfEach()
    {
        TestOutcome outcome = await Single("window Main\n  Title: \"Main\"\n  Text \"hello\"\n\nwindow Other\n  Title: \"Other\"\n  Text \"world\"\n\ntest Fails\n  Assert(false)\n");

        Assert.NotEmpty(outcome.Screenshots);
        foreach (string path in outcome.Screenshots)
        {
            Assert.StartsWith(harness.Shots, path);
            Assert.True(File.Exists(path));
            Assert.Equal([0x89, 0x50, 0x4E, 0x47], File.ReadAllBytes(path)[..4]);
        }

        Assert.Equal(outcome.Screenshots[0], outcome.Screenshot);
    }

    [Fact]
    public async Task AFailingTestWithoutWindowsHasNoScreenshot()
    {
        TestOutcome outcome = await Single("test Fails\n  Assert(false)\n");

        Assert.Null(outcome.Screenshot);
        Assert.Empty(outcome.Screenshots);
    }

    [Fact]
    public async Task APassingTestWithWindowsWritesNoScreenshot()
    {
        await Single("window Main\n  Text \"hello\"\n\ntest Passes\n  Assert(true)\n");

        Assert.False(Directory.Exists(harness.Shots) && Directory.GetFiles(harness.Shots).Length > 0);
    }

    [Fact]
    public async Task TheFilterRunsOnlyMatchingTests()
    {
        TestReport report = await harness.RunSource("test AddsOne\n  Assert(true)\n\ntest AddsTwo\n  Assert(true)\n\ntest Removes\n  Assert(true)\n", filter: "Adds");

        Assert.Equal(["AddsOne", "AddsTwo"], report.Results.Select(result => result.Name));
    }

    [Fact]
    public async Task AFilterThatMatchesNothingThrowsNotFound()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await harness.RunSource("test A\n  Assert(true)\n", filter: "Zzz"));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ATestThatNeverFinishesFailsAfterTheWallTimeout()
    {
        TestOutcome outcome = await Single("test Sleeps\n  Time.Sleep(1Hour)\n", timeout: TimeSpan.FromMilliseconds(400));

        Assert.False(outcome.Passed);
        Assert.Equal("TimeoutError", outcome.Kind);
        Assert.Contains("did not finish", outcome.Message);
    }

    [Fact]
    public async Task TheVirtualClockDoesNotMoveByItself()
    {
        TestOutcome outcome = await Single("test Frozen\n  constant first = Time.Monotonic()\n  Task.Start(() => Time.Sleep(1Second))\n  constant second = Time.Monotonic()\n  AssertEqual(first, second)\n");

        Assert.True(outcome.Passed, outcome.Message);
    }

    [Fact]
    public async Task AdvanceTimeMovesTheClockByExactlyTheDuration()
    {
        TestOutcome outcome = await Single("test Moves\n  constant first = Time.Monotonic()\n  Automation.AdvanceTime(1Hour)\n  constant second = Time.Monotonic()\n  AssertEqual(1Hour, second - first)\n");

        Assert.True(outcome.Passed, outcome.Message);
    }

    [Fact]
    public async Task TheVirtualTimeBudgetStopsARunawayAdvance()
    {
        TestRunRequest request = new() { File = harness.Write("budget.ctrl", "test Runaway\n  Automation.AdvanceTime(5Hours)\n"), VirtualTimeout = TimeSpan.FromHours(1) };

        TestReport report = await new TestRunnerFactory().Create(new WindowHostProvider(), harness.Shots).Run(request);

        TestOutcome outcome = Assert.Single(report.Results);
        Assert.False(outcome.Passed);
        Assert.Equal("TimeoutError", outcome.Kind);
        Assert.Contains("budget", outcome.Message);
    }

    [Fact]
    public async Task EachTestStartsWithEmptyStorage()
    {
        TestReport report = await harness.RunSource("state counter = 0 persisted\n\ntest First\n  AssertEqual(0, counter)\n  counter = 5\n\ntest Second\n  AssertEqual(0, counter)\n");

        Assert.All(report.Results, result => Assert.True(result.Passed, result.Message));
    }

    [Fact]
    public async Task EachTestStartsFromTheInitializersOfItsStates()
    {
        TestReport report = await harness.RunSource("state counter = 0\n\ntest First\n  counter = 5\n\ntest Second\n  AssertEqual(0, counter)\n");

        Assert.All(report.Results, result => Assert.True(result.Passed, result.Message));
    }

    [Fact]
    public async Task TheRealUserStorageIsNotTouched()
    {
        string previous = Environment.GetEnvironmentVariable("XDG_STATE_HOME") ?? string.Empty;
        TestReport report = await harness.RunSource("state counter = 0 persisted\n\ntest First\n  counter = 5\n");

        Assert.True(report.Passed);
        Assert.Equal(previous, Environment.GetEnvironmentVariable("XDG_STATE_HOME") ?? string.Empty);
    }

    [Fact]
    public async Task HostCallsThatReachTheMachineAreDeniedByDefault()
    {
        TestOutcome outcome = await Single("test Denied\n  Process.Run([\"true\"])\n");

        Assert.False(outcome.Passed);
        Assert.Equal("PermissionError", outcome.Kind);
        Assert.Contains("Starting a process reaches the real machine", outcome.Message);
    }

    [Fact]
    public async Task LiveModeLetsATestReachTheMachine()
    {
        TestOutcome outcome = await Single("test Live\n  constant result = Process.Run([\"true\"])\n  Assert(result.Success)\n", live: true);

        Assert.True(outcome.Passed, outcome.Message);
    }

    [Fact]
    public async Task AStubbedHostCallRunsWithoutLiveMode()
    {
        TestOutcome outcome = await Single("test Stubbed\n  Automation.Stub(Process.Run, () => ProcessResult(Success: true, ExitCode: 0, Output: \"fake\", ErrorOutput: \"\", Signal: null, Duration: 0Seconds))\n  AssertEqual(\"fake\", Process.Run([\"anything\"]).Output)\n");

        Assert.True(outcome.Passed, outcome.Message);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AChildStartedByATestReachesTheMachineOnlyInLiveMode(bool live, bool reached)
    {
        string child = harness.Write("child.ctrl", "function Main()\n  Runtime.SetResult(Process.Run([\"true\"]).Success)\n");

        TestOutcome outcome = await Single($"test Child\n  AssertEqual(true, Runtime.Execute(\"{child}\"))\n", live: live);

        Assert.True(outcome.Passed == reached, outcome.Message);
        if (!reached)
        {
            Assert.Contains("reaches the real machine", outcome.Message);
        }
    }

    [Theory]
    [InlineData("Terminal.Open([\"/bin/sh\"])")]
    [InlineData("System.Open(\"https://example.com\")")]
    [InlineData("System.Lock()")]
    [InlineData("Http.Get(\"http://127.0.0.1:1/\")")]
    [InlineData("Desktop.Clipboard.Clear()")]
    public async Task EveryKindOfMachineCallIsDeniedByDefault(string call)
    {
        TestOutcome outcome = await Single($"test Denied\n  {call}\n");

        Assert.False(outcome.Passed);
        Assert.Equal("PermissionError", outcome.Kind);
        Assert.Contains("reaches the real machine", outcome.Message);
    }

    [Fact]
    public async Task AnUnhandledErrorInAWindowHandlerFailsTheTest()
    {
        TestOutcome outcome = await Single("function Explode()\n  throw Error(ErrorKind.UserError, \"handler exploded\")\n\nwindow Main\n  Button \"Go\" => Explode()\n    Name: GoButton\n\ntest Clicks\n  Automation.Click(Main.GoButton)\n");

        Assert.False(outcome.Passed);
        Assert.Equal("UnhandledError", outcome.Kind);
        Assert.Contains("handler exploded", outcome.Message);
    }

    [Fact]
    public async Task AnErrorInOnStartFailsEveryTestWithoutAbortingTheRun()
    {
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await harness.RunSource("on Start\n  throw Error(ErrorKind.UserError, \"start broke\")\n\ntest A\n  Assert(true)\n"));

        Assert.Equal(InstanceStartFailure.Failed, failure.Failure);
        Assert.Contains("start broke", failure.Message);
    }

    [Fact]
    public async Task OnPrepareStubsReachOnStart()
    {
        TestOutcome outcome = await Single("state stamp = \"\"\n\non Prepare\n  Automation.Stub(Uuid.New, () => \"stubbed-id\")\n\non Start\n  stamp = Uuid.New()\n\ntest A\n  AssertEqual(\"stubbed-id\", stamp)\n");

        Assert.True(outcome.Passed, outcome.Message);
    }

    [Fact]
    public async Task DialogsCanBeStubbedWithFewerParameters()
    {
        TestOutcome outcome = await Single("state deleted = false\n\nfunction Delete()\n  if UserInterface.Dialog.Confirm(\"Delete it?\")\n    deleted = true\n\ntest Confirms\n  Automation.Stub(UserInterface.Dialog.Confirm, () => true)\n  Delete()\n  Assert(deleted)\n  AssertEqual([[\"Delete it?\", null]], Automation.CallsTo(UserInterface.Dialog.Confirm))\n");

        Assert.True(outcome.Passed, outcome.Message);
    }

    [Fact]
    public async Task AWindowOpenedByTheTestIsListed()
    {
        TestOutcome outcome = await Single("window Extra\n  Title: \"Extra\"\n  Text \"more\"\n\ntest Opens\n  AssertEqual(1, Automation.Windows().Length)\n  UserInterface.Open(Extra)\n  AssertEqual(2, Automation.Windows().Length)\n  Assert(Automation.Tree().Contains(\"more\"))\n");

        Assert.True(outcome.Passed, outcome.Message);
    }

    [Fact]
    public async Task AnInstanceThatEndsItselfDoesNotHangTheTest()
    {
        TestOutcome outcome = await Single("test Quits\n  Exit(0)\n");

        Assert.False(outcome.Passed);
        Assert.Contains("Exit", outcome.Message);
    }

    [Fact]
    public async Task TestsInImportedModulesAreNotRun()
    {
        harness.Write("lib.ctrl", "test LibraryTest\n  Assert(false)\n");

        TestReport report = await harness.RunSource("import \"lib.ctrl\"\n\ntest OwnTest\n  Assert(true)\n");

        Assert.Equal(["OwnTest"], report.Results.Select(result => result.Name));
    }

    [Fact]
    public async Task AnAutomationCallOutsideATestIsUnsupported()
    {
        string file = harness.Write("app.ctrl", "application\n  KeepAlive: true\n");
        TestRuntimeFolders folders = new(harness.Folder.Combine("rt"));
        await using IInstanceManager manager = new IInstanceManager.Factory().Create(new InstanceManagerOptions { RuntimeName = "outside", Folders = folders, WatchFiles = false });
        IInstance instance = await manager.Start(new StartRequest { File = file, Headless = true });

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await instance.Evaluate("Automation.Windows()"));

        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
        await instance.Stop();
    }

    [Fact]
    public async Task TestEntitiesAreIgnoredByARegularRun()
    {
        string file = harness.Write("app.ctrl", "application\n  KeepAlive: true\n\nstate ran = false\n\ntest Never\n  ran = true\n");
        TestRuntimeFolders folders = new(harness.Folder.Combine("rt2"));
        await using IInstanceManager manager = new IInstanceManager.Factory().Create(new InstanceManagerOptions { RuntimeName = "outside", Folders = folders, WatchFiles = false });
        IInstance instance = await manager.Start(new StartRequest { File = file, Headless = true });

        Assert.Equal("false", (await instance.Evaluate("ran")).ToText());
        await instance.Stop();
    }

    [Fact]
    public async Task TheReportHasTheTotalDuration()
    {
        TestReport report = await harness.RunSource("test A\n  Assert(true)\n");

        Assert.True(report.Duration > TimeSpan.Zero);
    }

    [Fact]
    public async Task AnEnvironmentStartsAFreshRunningInstanceAndStopsItOnDispose()
    {
        string file = harness.Write("env.ctrl", "state counter = 0\n\ntest A\n  Assert(true)\n");
        await using WindowHostProvider hosts = new();
        ITestEnvironment environment = await new TestEnvironmentFactory(hosts, harness.Shots).Create(new TestRunRequest { File = file });

        Assert.Equal(InstanceStatus.Running, environment.Instance.Status);
        Assert.NotNull(environment.Session.Run);
        Assert.Equal(["A"], environment.Instance.Tests.Select(test => test.Name));
        await environment.DisposeAsync();
        await environment.DisposeAsync();

        Assert.NotEqual(InstanceStatus.Running, environment.Instance.Status);
    }

    [Fact]
    public async Task AnEnvironmentRestartKeepsTheInstanceAndReplacesItsRun()
    {
        string file = harness.Write("env.ctrl", "state counter = 0 persisted\n\ntest A\n  Assert(true)\n");
        await using WindowHostProvider hosts = new();
        await using ITestEnvironment environment = await new TestEnvironmentFactory(hosts, harness.Shots).Create(new TestRunRequest { File = file });
        IInstanceRun first = environment.Session.Run!;

        await environment.Restart(true, new Dictionary<string, ScriptValue> { ["counter"] = new IntegerValue(8) });

        Assert.NotSame(first, environment.Session.Run);
        Assert.Equal(InstanceStatus.Running, environment.Instance.Status);
        Assert.Equal("8", (await environment.Instance.Evaluate("counter")).ToText());
    }

    [Fact]
    public async Task AnEnvironmentRestartWithoutValuesKeepsWhatWasSaved()
    {
        string file = harness.Write("env.ctrl", "state counter = 0 persisted\n\ntest A\n  Assert(true)\n");
        await using WindowHostProvider hosts = new();
        await using ITestEnvironment environment = await new TestEnvironmentFactory(hosts, harness.Shots).Create(new TestRunRequest { File = file });
        await environment.Instance.Evaluate("counter = 4");

        await environment.Restart(false, new Dictionary<string, ScriptValue>());

        Assert.Equal("4", (await environment.Instance.Evaluate("counter")).ToText());
    }

    [Fact]
    public async Task AFailedCreateLeavesNothingRunning()
    {
        await using WindowHostProvider hosts = new();

        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await new TestEnvironmentFactory(hosts, harness.Shots).Create(new TestRunRequest { File = harness.Folder.Combine("nope.ctrl") }));

        Assert.Equal(InstanceStartFailure.NotFound, failure.Failure);
    }
}
