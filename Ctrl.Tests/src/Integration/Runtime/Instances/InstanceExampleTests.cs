namespace Markwardt.ControlScript.Tests;

public sealed class InstanceExampleTests
{
    private string Example(string relative)
        => Path.Combine(RuntimeFixture.Examples(), relative);

    [Fact]
    public async Task CounterOpensAWindowAndClicksUpdateTheCount()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(Example("Counter.ctrl"));
        Assert.Equal(InstanceStatus.Running, instance.Status);
        Assert.Equal(1, instance.WindowCount);
        IUiInspector ui = instance.Ui!;
        IWindowInstance window = instance.UiRuntime!.Windows.Registry.Windows[0];
        await ui.Input(window, new UiInputAction { Kind = UiInputKind.Click, Target = "PlusButton" });
        await ui.Input(window, new UiInputAction { Kind = UiInputKind.Click, Target = "PlusButton" });
        string outline = await ui.Outline(window);
        Assert.Contains("Count: 2", outline);
        InstanceInspection inspection = await instance.Inspect();
        Assert.Contains(inspection.States, state => state.Name == "count" && state.Value == "2");
        await instance.Stop();
        Assert.Equal(InstanceStatus.Stopped, instance.Status);
        Assert.Equal(0, instance.ExitCode);
    }

    [Fact]
    public async Task EvaluateReadsAndChangesTopLevelState()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(Example("Counter.ctrl"));
        Assert.Equal("0", (await instance.Evaluate("count")).Describe());
        await instance.Evaluate("count = 41");
        Assert.Equal("42", (await instance.Evaluate("count + 1")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task CallInvokesAPublicFunction()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Calls.ctrl", "state total = 0\n\nfunction Add(amount: Integer) -> Integer\n  total += amount\n  total\n\nwindow MainWindow\n  Title: \"x\"\n  Text \"{total}\"\n");
        IInstance instance = await fixture.Start(file);
        Assert.Equal("5", (await instance.Call("Add", [new IntegerValue(5)])).Describe());
        Assert.Equal("8", (await instance.Call("Add", [new IntegerValue(3)])).Describe());
        await Assert.ThrowsAsync<ScriptException>(async () => await instance.Call("Missing", []));
        await instance.Stop();
    }

    [Fact]
    public async Task MainResultAndExitCodeAreRecorded()
    {
        await using RuntimeFixture fixture = new();
        InstanceOutcome outcome = await fixture.RunText("function Main()\n  Runtime.SetResult(Map(answer: 42))\n  Exit(3)\n");
        Assert.Equal(3, outcome.ExitCode);
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Equal("""Map(answer: 42)""", outcome.Result!.Describe());
    }

    [Fact]
    public async Task MainReturningAnIntegerIsTheExitCode()
    {
        await using RuntimeFixture fixture = new();
        InstanceOutcome outcome = await fixture.RunText("function Main() -> Integer\n  7\n");
        Assert.Equal(7, outcome.ExitCode);
    }

    [Fact]
    public async Task MainReturningAValueBecomesTheResult()
    {
        await using RuntimeFixture fixture = new();
        InstanceOutcome outcome = await fixture.RunText("function Main()\n  \"done\"\n");
        Assert.Equal(0, outcome.ExitCode);
        Assert.Equal("\"done\"", outcome.Result!.Describe());
    }

    [Fact]
    public async Task AnUncaughtErrorInMainFailsTheInstanceWithTheError()
    {
        await using RuntimeFixture fixture = new();
        InstanceOutcome outcome = await fixture.RunText("function Main()\n  throw Error(ErrorKind.UserError, \"boom\")\n");
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
        Assert.Equal(1, outcome.ExitCode);
        Assert.Equal("boom", outcome.Error!.Message);
    }

    [Fact]
    public async Task UsageErrorsExitWithCode64()
    {
        await using RuntimeFixture fixture = new();
        InstanceOutcome outcome = await fixture.RunText("function Main(count: Integer)\n  Print(count)\n", "--bogus");
        Assert.Equal(64, outcome.ExitCode);
    }

    [Fact]
    public async Task HelpExitsWithZeroAndPrintsUsage()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Help.ctrl", "/// Does things.\nfunction Main(count: Integer = 1)\n  Print(count)\n");
        IInstance instance = await fixture.Start(file, "--help");
        InstanceOutcome outcome = await instance.Wait();
        Assert.Equal(0, outcome.ExitCode);
        Assert.Contains(await fixture.Logs(instance), entry => entry.Message.Contains("count", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AScriptWithoutWindowsEndsWhenIdle()
    {
        await using RuntimeFixture fixture = new();
        InstanceOutcome outcome = await fixture.RunText("let x = 1\n");
        Assert.Equal(InstanceStatus.Stopped, outcome.Status);
    }

    [Fact]
    public async Task KeepAliveKeepsAnIdleInstanceRunning()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Alive.ctrl", "application\n  KeepAlive: true\n\nlet x = 1\n");
        IInstance instance = await fixture.Start(file);
        await Task.Delay(400);
        Assert.Equal(InstanceStatus.Running, instance.Status);
        await instance.Stop();
        Assert.Equal(InstanceStatus.Stopped, instance.Status);
    }

    [Fact]
    public async Task ClosingTheLastWindowEndsTheInstance()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(Example("Counter.ctrl"));
        await instance.UiRuntime!.Windows.Close(instance.UiRuntime.Windows.Registry.Windows[0], null, true);
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(InstanceStatus.Stopped, outcome.Status);
    }

    [Fact]
    public async Task ExitCalledFromAHandlerStopsTheInstance()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Quit.ctrl", "window MainWindow\n  Title: \"Quit\"\n  Button \"Quit\" => Exit(5)\n    Name: QuitButton\n");
        IInstance instance = await fixture.Start(file);
        await instance.Ui!.Input(instance.UiRuntime!.Windows.Registry.Windows[0], new UiInputAction { Kind = UiInputKind.Click, Target = "QuitButton" });
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(5, outcome.ExitCode);
    }

    [Fact]
    public async Task StopRunsTheStopHandlerAndFlushesPersistedStates()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Stop.ctrl", "state value = 1 persisted\n\non Stop => Log.Information(\"bye {value}\")\n\ntimer Tick every 1Second => value += 1\n\napplication\n  Name: \"Stopper\"\n");
        IInstance instance = await fixture.Start(file);
        await instance.Evaluate("value = 9");
        await instance.Stop();
        Assert.Contains(await fixture.Logs(instance), entry => entry.Message == "bye 9");
    }

    [Fact]
    public async Task PersistedStateSurvivesARestart()
    {
        await using RuntimeFixture fixture = new();
        string file = Example("Todo.ctrl");
        IInstance first = await fixture.Start(file);
        await first.Evaluate("draft = \"Buy milk\"");
        await first.Evaluate("Add()");
        await first.Stop();
        IInstance second = await fixture.Start(file);
        Assert.Equal("1", (await second.Evaluate("todos.Length")).Describe());
        Assert.Equal("\"Buy milk\"", (await second.Evaluate("todos.First().Description")).Describe());
        await second.Stop();
    }

    [Fact]
    public async Task FailedStartLeavesNoInstanceBehind()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Broken.ctrl", "function Main(\n");
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await fixture.Start(file));
        Assert.Equal(InstanceStartFailure.Diagnostics, failure.Failure);
        Assert.Empty(fixture.Manager.Instances);
    }

    [Fact]
    public async Task AnalysisErrorsAbortTheStartWithDiagnostics()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Bad.ctrl", "window MainWindow\n  Title: \"x\"\n  Text \"hi\"\n    Colour: #fff\n");
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await fixture.Start(file));
        Assert.NotEmpty(failure.Diagnostics);
        Assert.Empty(fixture.Manager.Instances);
    }

    [Fact]
    public async Task MissingFileIsNotFound()
    {
        await using RuntimeFixture fixture = new();
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await fixture.Start(Path.Combine(fixture.Work, "Nope.ctrl")));
        Assert.Equal(InstanceStartFailure.NotFound, failure.Failure);
    }

    [Fact]
    public async Task FindListsAndStopAllWork()
    {
        await using RuntimeFixture fixture = new();
        IInstance one = await fixture.Start(Example("Counter.ctrl"));
        IInstance two = await fixture.Start(Example("Counter.ctrl"));
        Assert.Same(one, fixture.Manager.Find(one.Id));
        Assert.Equal(2, fixture.Manager.FindAll(Example("Counter.ctrl")).Count);
        await fixture.Manager.StopAll();
        Assert.Equal(InstanceStatus.Stopped, one.Status);
        Assert.Equal(InstanceStatus.Stopped, two.Status);
    }

    [Fact]
    public async Task StartedAndStoppedEventsFire()
    {
        await using RuntimeFixture fixture = new();
        List<string> events = [];
        fixture.Manager.Started += instance => events.Add("started " + instance.Id);
        fixture.Manager.Stopped += instance => events.Add("stopped " + instance.Id);
        IInstance instance = await fixture.Start(Example("Counter.ctrl"));
        await instance.Stop();
        Assert.Equal(["started " + instance.Id, "stopped " + instance.Id], events);
    }

    [Fact]
    public async Task HelloRunsAProcessAndEnds()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Start(Example("Hello.ctrl"), "one", "two");
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(0, outcome.ExitCode);
        Assert.Contains(await fixture.Logs(instance), entry => entry.Message.StartsWith("Hello from ctrl, arguments:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RepeatedNodesAreIndexedByTheirKeyThroughTheNodeReference()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Rows.ctrl", "record Entry\n  Identifier: Integer key\n  Label: String\n\nstate entries: List<Entry> = [Entry(Identifier: 1, Label: \"a\"), Entry(Identifier: 2, Label: \"b\")]\n\nwindow MainWindow\n  Title: \"Rows\"\n\n  Column\n    for entry in entries\n      Button entry.Label\n        Name: RowButton\n");
        IInstance instance = await fixture.Start(file);
        Assert.Equal("2", (await instance.Evaluate("MainWindow.RowButton.Length")).Describe());
        Assert.Equal("<Node RowButton>", (await instance.Evaluate("MainWindow.RowButton[2]")).Describe());
        ScriptException missing = await Assert.ThrowsAsync<ScriptException>(async () => await instance.Evaluate("MainWindow.RowButton[99]"));
        Assert.Equal("NotFoundError", missing.Error.Kind.Name);
        await instance.Stop();
    }
}
