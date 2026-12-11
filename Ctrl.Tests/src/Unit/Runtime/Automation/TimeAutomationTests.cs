namespace Markwardt.ControlScript.Tests;

public sealed class TimeAutomationTests
{
    private readonly VirtualClock clock = new();
    private readonly Mock<IInstanceScheduler> scheduler = new();
    private readonly Mock<IUiRuntime> ui = new();
    private readonly Mock<IWindowHost> host = new();
    private IUiRuntime? runtime;

    public TimeAutomationTests()
    {
        scheduler.Setup(item => item.Settle(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        host.Setup(item => item.Settle(It.IsAny<IInstanceScheduler>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        host.Setup(item => item.Advance(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        ui.SetupGet(item => item.Host).Returns(host.Object);
    }

    private TimeAutomation Create(TimeSpan? budget = null, bool withUi = false)
    {
        runtime = withUi ? ui.Object : null;
        return new TimeAutomation(clock, () => scheduler.Object, () => runtime, budget ?? TimeSpan.FromDays(1), TimeSpan.FromMilliseconds(1));
    }

    private IScriptCallable Condition(Func<int, ScriptValue> answer)
    {
        int calls = 0;
        return new NativeCallable("condition", (_, _) => ValueTask.FromResult(answer(++calls)));
    }

    [Fact]
    public async Task AdvanceMovesTheClock()
    {
        await Create().Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(TimeSpan.FromMinutes(5), clock.Monotonic);
    }

    [Fact]
    public async Task AdvanceAddsUp()
    {
        TimeAutomation time = Create();

        await time.Advance(TimeSpan.FromSeconds(2));
        await time.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(TimeSpan.FromSeconds(5), clock.Monotonic);
    }

    [Fact]
    public async Task AdvanceByZeroIsAllowed()
    {
        await Create().Advance(TimeSpan.Zero);

        Assert.Equal(TimeSpan.Zero, clock.Monotonic);
    }

    [Fact]
    public async Task AdvanceRejectsANegativeDuration()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Advance(TimeSpan.FromSeconds(-1)));

        Assert.Equal("ValueError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task AdvanceRejectsMovingBeyondTheBudget()
    {
        TimeAutomation time = Create(TimeSpan.FromMinutes(10));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await time.Advance(TimeSpan.FromMinutes(11)));

        Assert.Equal("TimeoutError", failure.Error.Kind.Name);
        Assert.Equal(TimeSpan.Zero, clock.Monotonic);
    }

    [Fact]
    public async Task TheBudgetCountsEverythingAlreadyMoved()
    {
        TimeAutomation time = Create(TimeSpan.FromMinutes(10));
        await time.Advance(TimeSpan.FromMinutes(6));

        await Assert.ThrowsAsync<ScriptException>(async () => await time.Advance(TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public async Task TheBudgetMayBeUsedExactly()
    {
        await Create(TimeSpan.FromMinutes(10)).Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(TimeSpan.FromMinutes(10), clock.Monotonic);
    }

    [Fact]
    public async Task TheBudgetStartsAtTheClockWhenTheAutomationIsCreated()
    {
        await clock.Advance(TimeSpan.FromHours(5));
        TimeAutomation time = Create(TimeSpan.FromMinutes(10));

        await time.Advance(TimeSpan.FromMinutes(9));

        Assert.Equal(TimeSpan.FromHours(5) + TimeSpan.FromMinutes(9), clock.Monotonic);
    }

    [Fact]
    public async Task AdvanceResumesSleepersThatFallDue()
    {
        TimeAutomation time = Create();
        Task sleeper = clock.Sleep(TimeSpan.FromSeconds(3)).AsTask();

        await time.Advance(TimeSpan.FromSeconds(2));
        Assert.False(sleeper.IsCompleted);
        await time.Advance(TimeSpan.FromSeconds(2));

        await sleeper.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task AdvanceLetsTheWindowsAdvanceToo()
    {
        await Create(withUi: true).Advance(TimeSpan.FromSeconds(2));

        host.Verify(item => item.Advance(TimeSpan.FromSeconds(2), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AdvanceWithoutWindowsSkipsTheHost()
    {
        await Create().Advance(TimeSpan.FromSeconds(2));

        host.Verify(item => item.Advance(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AdvanceSettlesBeforeAndAfter()
    {
        await Create(withUi: true).Advance(TimeSpan.FromSeconds(1));

        host.Verify(item => item.Settle(scheduler.Object, It.IsAny<CancellationToken>()), Times.AtLeast(2));
    }

    [Fact]
    public async Task SettleUsesTheSchedulerWithoutWindows()
    {
        await Create().Settle();

        scheduler.Verify(item => item.Settle(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SettleUsesTheHostWithWindows()
    {
        await Create(withUi: true).Settle();

        host.Verify(item => item.Settle(scheduler.Object, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WaitUntilReturnsAtOnceWhenTheConditionHolds()
    {
        await Create().WaitUntil(Condition(_ => ConditionValue.True), TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.Zero, clock.Monotonic);
    }

    [Fact]
    public async Task WaitUntilCallsTheConditionUntilItIsTrue()
    {
        int seen = 0;
        IScriptCallable condition = Condition(call =>
        {
            seen = call;
            return ConditionValue.Of(call >= 3);
        });

        await Create().WaitUntil(condition, TimeSpan.FromSeconds(5));

        Assert.Equal(3, seen);
    }

    [Fact]
    public async Task WaitUntilMovesVirtualTimeWhileItWaits()
    {
        await Create().WaitUntil(Condition(call => ConditionValue.Of(call >= 3)), TimeSpan.FromSeconds(5));

        Assert.True(clock.Monotonic > TimeSpan.Zero);
    }

    [Fact]
    public async Task WaitUntilFiresTimersThatTheConditionDependsOn()
    {
        TimeAutomation time = Create();
        bool fired = false;
        _ = Task.Run(async () =>
        {
            await clock.Sleep(TimeSpan.FromMilliseconds(30));
            fired = true;
        });

        await time.WaitUntil(Condition(_ => ConditionValue.Of(fired)), TimeSpan.FromSeconds(5));

        Assert.True(fired);
    }

    [Fact]
    public async Task WaitUntilTimesOutInVirtualTime()
    {
        TimeAutomation time = Create();

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await time.WaitUntil(Condition(_ => ConditionValue.False), TimeSpan.FromMilliseconds(40)));

        Assert.Equal("TimeoutError", failure.Error.Kind.Name);
        Assert.True(clock.Monotonic >= TimeSpan.FromMilliseconds(40));
    }

    [Fact]
    public async Task WaitUntilTimeoutNamesTheTimeout()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().WaitUntil(Condition(_ => ConditionValue.False), TimeSpan.FromMilliseconds(20)));

        Assert.Contains("00:00:00.0200000", failure.Message);
    }

    [Fact]
    public async Task WaitUntilRejectsAConditionThatDoesNotReturnABoolean()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().WaitUntil(Condition(_ => new IntegerValue(1)), TimeSpan.FromSeconds(1)));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
        Assert.Contains("Integer", failure.Message);
    }

    [Fact]
    public async Task WaitUntilPropagatesErrorsOfTheCondition()
    {
        IScriptCallable condition = new NativeCallable("c", (_, _) => throw ScriptException.ValueError("bad"));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Create().WaitUntil(condition, TimeSpan.FromSeconds(1)));

        Assert.Equal("bad", failure.Message);
    }

    [Fact]
    public async Task WaitUntilStopsWhenCancelled()
    {
        using CancellationTokenSource source = new();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await Create().WaitUntil(Condition(_ => ConditionValue.False), TimeSpan.FromSeconds(30), source.Token));
    }

    [Fact]
    public async Task WaitUntilWithAZeroTimeoutChecksOnce()
    {
        int calls = 0;
        IScriptCallable condition = Condition(call =>
        {
            calls = call;
            return ConditionValue.False;
        });

        await Assert.ThrowsAsync<ScriptException>(async () => await Create().WaitUntil(condition, TimeSpan.Zero));

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task WaitUntilRespectsTheBudget()
    {
        TimeAutomation time = Create(TimeSpan.FromMilliseconds(10));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await time.WaitUntil(Condition(_ => ConditionValue.False), TimeSpan.FromHours(1)));

        Assert.Equal("TimeoutError", failure.Error.Kind.Name);
        Assert.Contains("budget", failure.Message);
    }
}
