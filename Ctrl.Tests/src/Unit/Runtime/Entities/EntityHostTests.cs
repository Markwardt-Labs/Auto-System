namespace Markwardt.ControlScript.Tests;

public sealed class EntityHostTests : IAsyncLifetime
{
    private readonly EntityHarness harness = new();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await harness.DisposeAsync();

    [Fact]
    public async Task AttachCreatesEntitiesWithoutRunningThem()
    {
        await harness.Attach("state ticks = 0\ntimer Tick every 1Second => ticks += 1\nservice Work\n  Time.Sleep(1Hour)\n");
        Assert.Equal([("Timer", "Tick", false), ("Service", "Work", false)], harness.Host.Describe().Select(info => (info.Kind, info.Name, info.IsRunning)));
    }

    [Fact]
    public async Task LaunchStartsTimersThatAreNotPausedAndServices()
    {
        await harness.Attach("timer Run every 1Second => null\ntimer Held every 1Second paused => null\nservice Work\n  Time.Sleep(1Hour)\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        Assert.Equal([true, false, true], harness.Host.Describe().Select(info => info.IsRunning));
    }

    [Fact]
    public async Task ATimerTicksWithVirtualTime()
    {
        await harness.Attach("state ticks = 0\ntimer Tick every 1Second => ticks += 1\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal("3", harness.State("ticks").Describe());
    }

    [Fact]
    public async Task AnAfterTimerFiresOnceAndStops()
    {
        await harness.Attach("state fired = 0\ntimer Once after 2Seconds => fired += 1\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal("1", harness.State("fired").Describe());
        Assert.False(harness.Host.Find("Once")!.IsRunning);
    }

    [Fact]
    public async Task StartAndStopMembersControlATimer()
    {
        await harness.Attach("state ticks = 0\ntimer Tick every 1Second paused => ticks += 1\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal("0", harness.State("ticks").Describe());
        await harness.OnScheduler(async () => await ((FunctionValue)harness.Member("Tick", "Start")).Callable.Invoke(CallArguments.Empty));
        await harness.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("2", harness.State("ticks").Describe());
        Assert.Equal("true", harness.Member("Tick", "IsRunning").Describe());
        await harness.OnScheduler(async () => await ((FunctionValue)harness.Member("Tick", "Stop")).Callable.Invoke(CallArguments.Empty));
        await harness.Clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal("2", harness.State("ticks").Describe());
        Assert.Equal("false", harness.Member("Tick", "IsRunning").Describe());
    }

    [Fact]
    public async Task ScriptsReachTimerMembersThroughTheEntityValue()
    {
        await harness.Attach("timer Tick every 1Second paused => null\nfunction Probe() => Tick.IsRunning\nfunction Begin()\n  Tick.Start()\n");
        ScriptValue before = await harness.OnScheduler(async () => await harness.Program.CallFunction("Probe", CallArguments.Empty));
        Assert.Equal("false", before.Describe());
        await harness.OnScheduler(async () => await harness.Program.CallFunction("Begin", CallArguments.Empty));
        ScriptValue after = await harness.OnScheduler(async () => await harness.Program.CallFunction("Probe", CallArguments.Empty));
        Assert.Equal("true", after.Describe());
    }

    [Fact]
    public async Task AnUnknownTimerMemberIsAReferenceError()
    {
        await harness.Attach("timer Tick every 1Second => null\n");
        Assert.Equal("ReferenceError", Assert.Throws<ScriptException>(() => harness.Member("Tick", "Bogus")).Error.Kind.Name);
    }

    [Fact]
    public async Task ATimerPeriodBelowTenMillisecondsIsRefused()
    {
        harness.Source.Add("/app/Main.ctrl", "timer Fast every 5Milliseconds => null\n");
        await harness.Load("timer Fast every 5Milliseconds => null\n");
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await harness.OnScheduler(async () => await harness.Host.Attach(harness.Program)));
        Assert.Equal("ValueError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ATimerIntervalThatIsNotADurationIsATypeError()
    {
        await harness.Load("timer Odd every 5 => null\n");
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await harness.OnScheduler(async () => await harness.Host.Attach(harness.Program)));
        Assert.Equal("TypeError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task AtMostSixtyFourTimersAreAllowed()
    {
        string many = string.Concat(Enumerable.Range(0, 65).Select(index => $"timer T{index} every 1Second => null\n"));
        await harness.Load(many);
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await harness.OnScheduler(async () => await harness.Host.Attach(harness.Program)));
        Assert.Contains("at most 64", failure.Message);
    }

    [Fact]
    public async Task SixtyFourTimersAreFine()
    {
        string many = string.Concat(Enumerable.Range(0, 64).Select(index => $"timer T{index} every 1Second => null\n"));
        await harness.Attach(many);
        Assert.Equal(64, harness.Host.Describe().Count);
    }

    [Fact]
    public async Task AServiceRunsUntilStopped()
    {
        await harness.Attach("state started = 0\nservice Work\n  started += 1\n  Time.Sleep(1Hour)\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Scheduler.Settle();
        Assert.Equal("1", harness.State("started").Describe());
        Assert.True(harness.Host.Find("Work")!.IsRunning);
        await harness.OnScheduler(async () => await harness.Host.Find("Work")!.Stop());
        Assert.False(harness.Host.Find("Work")!.IsRunning);
    }

    [Fact]
    public async Task AServiceWithRestartRunsAgainAfterTheDelay()
    {
        await harness.Attach("state runs = 0\nservice Flaky restart 2Seconds\n  runs += 1\n  throw Error(ErrorKind.UserError, \"x\")\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Scheduler.Settle();
        Assert.Equal("1", harness.State("runs").Describe());
        await harness.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("2", harness.State("runs").Describe());
        Assert.Equal("1", harness.Member("Flaky", "Restarts").Describe());
    }

    [Fact]
    public async Task AServiceWithoutRestartStaysStoppedAndReportsTheFailure()
    {
        await harness.Attach("state runs = 0\nservice Once\n  runs += 1\n  throw Error(ErrorKind.UserError, \"x\")\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Scheduler.Settle();
        await harness.Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal("1", harness.State("runs").Describe());
        Assert.False(harness.Host.Find("Once")!.IsRunning);
        Assert.Contains(harness.Failures, failure => failure.Name.Contains("Once", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheDefaultRestartDelayIsOneSecond()
    {
        await harness.Attach("state runs = 0\nservice Flaky restart\n  runs += 1\n  throw Error(ErrorKind.UserError, \"x\")\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Scheduler.Settle();
        await harness.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("2", harness.State("runs").Describe());
    }

    [Fact]
    public async Task ARestartDelayBelowOneSecondIsRefused()
    {
        await harness.Load("service Flaky restart 500Milliseconds\n  null\n");
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await harness.OnScheduler(async () => await harness.Host.Attach(harness.Program)));
        Assert.Equal("ValueError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ARestartDelayThatIsNotADurationIsATypeError()
    {
        await harness.Load("service Flaky restart 3\n  null\n");
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await harness.OnScheduler(async () => await harness.Host.Attach(harness.Program)));
        Assert.Equal("TypeError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ServiceMembersAreReadable()
    {
        await harness.Attach("service Work\n  Time.Sleep(1Hour)\n");
        Assert.Equal("false", harness.Member("Work", "IsRunning").Describe());
        Assert.Equal("0", harness.Member("Work", "Restarts").Describe());
        Assert.Equal("ReferenceError", Assert.Throws<ScriptException>(() => harness.Member("Work", "Bogus")).Error.Kind.Name);
    }

    [Fact]
    public async Task TheBodyOfTheCurrentDefinitionRunsAtEachTick()
    {
        await harness.Attach("state label = \"\"\ntimer Tick every 1Second => label = \"old\"\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("\"old\"", harness.State("label").Describe());
        IScriptProgram next = await harness.Loader.Load("/app/Main.ctrl", new ProgramLoadOptions { Reactive = harness.Graph });
        harness.Source.Add("/app/Main.ctrl", "state label = \"\"\ntimer Tick every 1Second => label = \"new\"\n");
        next = await harness.Loader.Load("/app/Main.ctrl", new ProgramLoadOptions { Reactive = harness.Graph });
        await harness.OnScheduler(async () => await next.Initialize());
        EntityChanges changes = await harness.OnScheduler(async () => await harness.Host.Swap(next));
        Assert.Empty(changes.Added);
        Assert.Empty(changes.Removed);
        await harness.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("\"new\"", ((IStateCell)next.Entry.Scope.FindLocal("label")!.State!).Value.Describe());
    }

    [Fact]
    public async Task SwapReportsAddedAndRemovedEntitiesAndStartsNewOnes()
    {
        await harness.Attach("timer Old every 1Second => null\nservice Gone\n  Time.Sleep(1Hour)\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        harness.Source.Add("/app/Main.ctrl", "state fresh = 0\ntimer Fresh every 1Second => fresh += 1\ntimer Old every 1Second => null\n");
        IScriptProgram next = await harness.Loader.Load("/app/Main.ctrl", new ProgramLoadOptions { Reactive = harness.Graph });
        await harness.OnScheduler(async () => await next.Initialize());
        EntityChanges changes = await harness.OnScheduler(async () => await harness.Host.Swap(next));
        Assert.Equal(["Timer Fresh"], changes.Added);
        Assert.Equal(["Service Gone"], changes.Removed);
        Assert.True(harness.Host.Find("Fresh")!.IsRunning);
        Assert.Null(harness.Host.Find("Gone"));
        await harness.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("2", ((IStateCell)next.Entry.Scope.FindLocal("fresh")!.State!).Value.Describe());
    }

    [Fact]
    public async Task ATimerWhoseIntervalChangedKeepsItsRunningState()
    {
        await harness.Attach("state ticks = 0\ntimer Tick every 10Seconds paused => ticks += 1\ntimer Live every 10Seconds => null\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        harness.Source.Add("/app/Main.ctrl", "state ticks = 0\ntimer Tick every 1Second paused => ticks += 1\ntimer Live every 1Second => null\n");
        IScriptProgram next = await harness.Loader.Load("/app/Main.ctrl", new ProgramLoadOptions { Reactive = harness.Graph });
        await harness.OnScheduler(async () => await next.Initialize());
        await harness.OnScheduler(async () => await harness.Host.Swap(next));
        Assert.False(harness.Host.Find("Tick")!.IsRunning);
        Assert.True(harness.Host.Find("Live")!.IsRunning);
        Assert.Equal(TimeSpan.FromSeconds(1), ((TimerEntity)harness.Host.Find("Live")!).Interval);
    }

    [Fact]
    public async Task HandlersAreLoadedFromTheProgram()
    {
        await harness.Attach("state log = \"\"\non Start\n  log += \"a\"\non Start\n  log += \"b\"\non Stop => log += \"z\"\n");
        Assert.True(harness.Host.Handlers.Has("Start"));
        Assert.True(harness.Host.Handlers.Has("Stop"));
        Assert.False(harness.Host.Handlers.Has("Message"));
        await harness.OnScheduler(async () => await harness.Host.Handlers.Run("Start", []));
        Assert.Equal("\"ab\"", harness.State("log").Describe());
    }

    [Fact]
    public async Task StopStopsEveryEntity()
    {
        await harness.Attach("timer A every 1Second => null\nservice B\n  Time.Sleep(1Hour)\n");
        await harness.OnScheduler(() => harness.Host.Launch());
        await harness.OnScheduler(async () => await harness.Host.Stop());
        Assert.All(harness.Host.Describe(), info => Assert.False(info.IsRunning));
    }

    [Fact]
    public async Task DisposeForgetsTheEntities()
    {
        await harness.Attach("timer A every 1Second => null\n");
        harness.Host.Dispose();
        Assert.Empty(harness.Host.Describe());
        Assert.Null(harness.Host.Find("A"));
    }

    [Fact]
    public async Task EntityNamesWithoutALiveEntityRaiseUnsupportedError()
    {
        await harness.Attach("timer A every 1Second => null\n");
        IEntityMembers members = new EntityProxy(harness.Host, "Timer", "Other");
        Assert.Equal("UnsupportedError", Assert.Throws<ScriptException>(() => members.GetMember("IsRunning")).Error.Kind.Name);
    }
}
