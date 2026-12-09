namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class EntityLifecycleTests
{
    private string Lifecycle()
        => Path.Combine(RuntimeFixture.Examples(), "Language", "Lifecycle.ctrl");

    private RuntimeFixture Fixture()
        => new();

    [Fact]
    public async Task LifecycleCheckExitsWithZeroAndReturnsItsResult()
    {
        await using RuntimeFixture fixture = Fixture();
        InstanceOutcome outcome = await fixture.Run(Lifecycle(), "--check");
        Assert.Equal(0, outcome.ExitCode);
        Assert.Contains("trayReady: true", outcome.Result!.Describe());
        Assert.Contains("--check", outcome.Result.Describe());
    }

    [Fact]
    public async Task LifecycleFailArgumentExitsWithThree()
    {
        await using RuntimeFixture fixture = Fixture();
        InstanceOutcome outcome = await fixture.Run(Lifecycle(), "--fail");
        Assert.Equal(3, outcome.ExitCode);
        Assert.Equal(InstanceStatus.Failed, outcome.Status);
    }

    [Fact]
    public async Task LifecycleRunsKeepAliveWithWindowTrayTimerAndHandlers()
    {
        await using RuntimeFixture fixture = Fixture();
        IInstance instance = await fixture.Start(Lifecycle());
        Assert.Equal(InstanceStatus.Running, instance.Status);
        Assert.Equal("Lifecycle Demo", instance.Name);
        Assert.Equal("Follows an instance from load to stop and shows what each stage does", instance.Description);
        Assert.True(instance.IsCallable);
        Assert.Equal(1, instance.WindowCount);
        Assert.Single(fixture.Trays.Icons);
        Assert.Equal("utilities-system-monitor", fixture.Trays.Icons[0].Model.Icon);
        Assert.Equal(5, fixture.Trays.Icons[0].Model.Items.Count);
        Assert.Equal("true", (await instance.Evaluate("Heartbeat.IsRunning")).Describe());
        Assert.Equal("false", (await instance.Evaluate("IdleReminder.IsRunning")).Describe());
        await instance.Evaluate("Heartbeat.Stop()");
        Assert.Equal("false", (await instance.Evaluate("Heartbeat.IsRunning")).Describe());
        await instance.Send(new StringValue("toggle"));
        await fixture.WaitFor(() => instance.Evaluate("Heartbeat.IsRunning").AsTask().Result.Describe() == "true");
        Assert.Equal("\"toggle\"", (await instance.Evaluate("lastMessage")).Describe().Replace("\\\"", "\""));
        await instance.Stop();
        Assert.Equal(InstanceStatus.Stopped, instance.Status);
        Assert.True(fixture.Trays.Icons[0].IsDisposed);
    }

    [Fact]
    public async Task TimerTicksIncrementState()
    {
        await using RuntimeFixture fixture = Fixture();
        IInstance instance = await fixture.Start(Lifecycle());
        await fixture.WaitFor(() => instance.Evaluate("ticks").AsTask().Result.Describe() != "0", 8);
        await instance.Stop();
    }

    [Fact]
    public async Task TrayModelFollowsReactiveStateAndRunsMenuHandlers()
    {
        await using RuntimeFixture fixture = Fixture();
        IInstance instance = await fixture.Start(Lifecycle());
        FakeTrayIcon icon = fixture.Trays.Icons[0];
        Assert.Contains("Heartbeat", icon.Model.Tooltip);
        TrayMenuItem running = icon.Model.Items.First(item => item.Label == "Heartbeat running");
        Assert.True(running.Checked);
        icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem, ItemId = running.Id });
        await fixture.WaitFor(() => instance.Evaluate("Heartbeat.IsRunning").AsTask().Result.Describe() == "false");
        await fixture.WaitFor(() => icon.Model.Items.First(item => item.Label == "Heartbeat running").Checked == false);
        icon.Raise(new TrayEvent { Kind = TrayEventKind.MenuItem, ItemId = icon.Model.Items.First(item => item.Label == "Quit").Id });
        InstanceOutcome outcome = await instance.Wait().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(0, outcome.ExitCode);
    }

    [Fact]
    public async Task TrayMembersAreReadableAndNoTrayHostLogsAWarning()
    {
        await using RuntimeFixture fixture = Fixture();
        fixture.Trays.IsSupported = false;
        IInstance instance = await fixture.Start(Lifecycle());
        Assert.Empty(fixture.Trays.Icons);
        Assert.Equal("\"utilities-system-monitor\"", (await instance.Evaluate("StatusIcon.Icon")).Describe());
        Assert.Contains(await fixture.Logs(instance), entry => entry.Level == "Warning" && entry.Message.Contains("notification area", StringComparison.Ordinal));
        await instance.Stop();
    }

    [Fact]
    public async Task PausedTimerStartsOnlyWhenStarted()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Paused.ctrl", "state fired = 0\n\ntimer Once after 50Milliseconds paused => fired += 1\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        await Task.Delay(150);
        Assert.Equal("0", (await instance.Evaluate("fired")).Describe());
        await instance.Evaluate("Once.Start()");
        await fixture.WaitFor(() => instance.Evaluate("fired").AsTask().Result.Describe() == "1");
        await Task.Delay(150);
        Assert.Equal("1", (await instance.Evaluate("fired")).Describe());
        Assert.Equal("false", (await instance.Evaluate("Once.IsRunning")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task ServiceRestartsAfterAFailure()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Service.ctrl", "state runs = 0\n\nservice Flaky restart 1Second\n  runs += 1\n  throw Error(ErrorKind.UserError, \"nope\")\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        await fixture.WaitFor(() => instance.Evaluate("runs").AsTask().Result.Describe() == "2", 6);
        Assert.Equal("true", (await instance.Evaluate("Flaky.IsRunning")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task ServiceWithoutRestartStaysStopped()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Service.ctrl", "state runs = 0\n\nservice Once\n  runs += 1\n  throw Error(ErrorKind.UserError, \"nope\")\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        await fixture.WaitFor(() => instance.Evaluate("Once.IsRunning").AsTask().Result.Describe() == "false");
        Assert.Equal("1", (await instance.Evaluate("runs")).Describe());
        Assert.Contains(await fixture.Logs(instance), entry => entry.Level == "Error" && entry.Message.Contains("nope", StringComparison.Ordinal));
        await instance.Stop();
    }

    [Fact]
    public async Task OnErrorReplacesTheDefaultLog()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Errors.ctrl", "state caught = \"\"\n\non Error(failure)\n  caught = failure.Message\n\nservice Broken\n  throw Error(ErrorKind.UserError, \"handled\")\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        await fixture.WaitFor(() => instance.Evaluate("caught").AsTask().Result.Describe() == "\"handled\"");
        Assert.DoesNotContain(await fixture.Logs(instance), entry => entry.Level == "Error");
        await instance.Stop();
    }

    [Fact]
    public async Task StartHandlerRunsBeforeMainAndPrepareOnlyInTests()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Order.ctrl", "state order = \"\"\n\non Prepare\n  order += \"P\"\n\non Start\n  order += \"S\"\n\nfunction Main()\n  order += \"M\"\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        Assert.Equal("\"SM\"", (await instance.Evaluate("order")).Describe());
        await instance.Stop();
        IInstance test = await fixture.Manager.Start(new StartRequest { File = file, Headless = true, IsTest = true });
        Assert.Equal("\"PS\"", (await test.Evaluate("order")).Describe());
        await test.Stop();
    }

    [Fact]
    public async Task TestEntitiesAreExposedForTheRunner()
    {
        await using RuntimeFixture fixture = new();
        IInstance instance = await fixture.Manager.Start(new StartRequest { File = Path.Combine(RuntimeFixture.Examples(), "Todo.ctrl"), Headless = true, IsTest = true });
        Assert.Equal(["AddingATodoClearsTheDraft", "TypingAndPressingEnterAddsATodo", "ClearingRemovesOnlyFinishedTodos"], instance.Tests.Select(test => test.Name));
        await instance.Stop();
    }

    [Fact]
    public async Task TooManyTimersAreRefused()
    {
        await using RuntimeFixture fixture = new();
        string timers = string.Concat(Enumerable.Range(0, 65).Select(index => $"timer T{index} every 1Second => null\n"));
        InstanceStartException failure = await Assert.ThrowsAsync<InstanceStartException>(async () => await fixture.Start(fixture.Write("Timers.ctrl", timers + "\napplication\n  KeepAlive: true\n")));
        Assert.Equal(InstanceStartFailure.Failed, failure.Failure);
    }

    [Fact]
    public async Task ATimerIntervalBelowTenMillisecondsIsRefused()
    {
        await using RuntimeFixture fixture = new();
        await Assert.ThrowsAsync<InstanceStartException>(async () => await fixture.Start(fixture.Write("Fast.ctrl", "timer T every 5Milliseconds => null\n\napplication\n  KeepAlive: true\n")));
    }
}
