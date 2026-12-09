namespace Markwardt.ControlScript.Tests;

public sealed class FunctionPolicyTests
{
    private FunctionPolicies Policies(SchedulerHarness h)
        => new(h.Scheduler, h.Clock);

    private TaskHandle Call(SchedulerHarness h, IScriptCallable callable, params ScriptValue[] arguments)
        => h.Start(async token => await callable.Invoke(CallArguments.Of(arguments), token));

    [Fact]
    public async Task ExclusiveIgnoresCallsWhileOneIsSuspended()
    {
        await using SchedulerHarness h = new();
        Gate gate = new();
        int calls = 0;
        Mock<IScriptCallable> inner = new();
        inner.SetupGet(callable => callable.Name).Returns("Save");
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>(async (_, _) =>
        {
            Interlocked.Increment(ref calls);
            await gate.Wait();
            return new IntegerValue(calls);
        });
        IScriptCallable exclusive = Policies(h).Exclusive(inner.Object);

        TaskHandle first = Call(h, exclusive);
        await h.Settle();
        TaskHandle second = Call(h, exclusive);
        TaskHandle third = Call(h, exclusive);
        await h.Settle();

        Assert.IsType<NullValue>(await h.Await(second));
        Assert.IsType<NullValue>(await h.Await(third));
        Assert.Equal(1, calls);
        Assert.Equal("Save", exclusive.Name);

        gate.Open();
        Assert.Equal(1, ((IntegerValue)await h.Await(first)).Value);

        TaskHandle fourth = Call(h, exclusive);
        Assert.Equal(2, ((IntegerValue)await h.Await(fourth)).Value);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ExclusiveAllowsTheNextCallAfterAFailure()
    {
        await using SchedulerHarness h = new();
        int calls = 0;
        Mock<IScriptCallable> inner = new();
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>((_, _) =>
            ++calls == 1 ? throw ScriptException.UserError("first fails") : ValueTask.FromResult<ScriptValue>(new IntegerValue(calls)));
        IScriptCallable exclusive = Policies(h).Exclusive(inner.Object);

        await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(Call(h, exclusive)));
        ScriptValue second = await h.Await(Call(h, exclusive));

        Assert.Equal(2, ((IntegerValue)second).Value);
    }

    [Fact]
    public async Task QueuedRunsCallsOneAtATimeInArrivalOrder()
    {
        await using SchedulerHarness h = new();
        Mock<IScriptCallable> inner = new();
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>(async (arguments, token) =>
        {
            long id = ((IntegerValue)arguments.Positional[0]).Value;
            h.Note($"start {id}");
            await h.Sleep(10, token);
            h.Note($"end {id}");
            return new IntegerValue(id * 100);
        });
        IScriptCallable queued = Policies(h).Queued(inner.Object);

        TaskHandle first = Call(h, queued, new IntegerValue(1));
        TaskHandle second = Call(h, queued, new IntegerValue(2));
        TaskHandle third = Call(h, queued, new IntegerValue(3));
        await h.Settle();
        Assert.Equal(["start 1"], h.Log);

        await h.Advance(TimeSpan.FromMilliseconds(30));

        Assert.Equal(["start 1", "end 1", "start 2", "end 2", "start 3", "end 3"], h.Log);
        Assert.Equal(100, ((IntegerValue)await h.Await(first)).Value);
        Assert.Equal(200, ((IntegerValue)await h.Await(second)).Value);
        Assert.Equal(300, ((IntegerValue)await h.Await(third)).Value);
    }

    [Fact]
    public async Task QueuedCallThatFailsDoesNotBlockTheQueue()
    {
        await using SchedulerHarness h = new();
        Mock<IScriptCallable> inner = new();
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>(async (arguments, token) =>
        {
            long id = ((IntegerValue)arguments.Positional[0]).Value;
            await h.Sleep(5, token);
            return id == 1 ? throw ScriptException.UserError("one failed") : new IntegerValue(id);
        });
        IScriptCallable queued = Policies(h).Queued(inner.Object);
        TaskHandle first = Call(h, queued, new IntegerValue(1));
        Task<ScriptValue> firstWait = first.Wait().AsTask();
        TaskHandle second = Call(h, queued, new IntegerValue(2));
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(10));

        await Assert.ThrowsAsync<ScriptException>(() => firstWait);
        Assert.Equal(2, ((IntegerValue)await h.Await(second)).Value);
    }

    [Fact]
    public async Task QueuedCallCancelledWhileWaitingLeavesTheQueueIntact()
    {
        await using SchedulerHarness h = new();
        Mock<IScriptCallable> inner = new();
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>(async (arguments, token) =>
        {
            long id = ((IntegerValue)arguments.Positional[0]).Value;
            h.Note($"start {id}");
            await h.Sleep(10, token);
            return new IntegerValue(id);
        });
        IScriptCallable queued = Policies(h).Queued(inner.Object);
        TaskHandle first = Call(h, queued, new IntegerValue(1));
        TaskHandle second = Call(h, queued, new IntegerValue(2));
        TaskHandle third = Call(h, queued, new IntegerValue(3));
        await h.Settle();

        second.Cancel();
        await h.Settle();
        await h.Advance(TimeSpan.FromMilliseconds(20));

        Assert.Equal(TaskState.Cancelled, second.State);
        Assert.Equal(1, ((IntegerValue)await h.Await(first)).Value);
        Assert.Equal(3, ((IntegerValue)await h.Await(third)).Value);
        Assert.Equal(["start 1", "start 3"], h.Log);
    }

    [Fact]
    public async Task DebouncedRunsOnlyTheLastCallOfABurstAfterTheQuietPeriod()
    {
        await using SchedulerHarness h = new();
        List<long> received = [];
        Mock<IScriptCallable> inner = new();
        inner.SetupGet(callable => callable.Name).Returns("Search");
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>((arguments, _) =>
        {
            lock (received)
            {
                received.Add(((IntegerValue)arguments.Positional[0]).Value);
            }

            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });
        IScriptCallable debounced = Policies(h).Debounced(inner.Object, TimeSpan.FromMilliseconds(300));

        ScriptValue first = await h.Await(Call(h, debounced, new IntegerValue(1)));
        await h.Advance(TimeSpan.FromMilliseconds(100));
        ScriptValue second = await h.Await(Call(h, debounced, new IntegerValue(2)));
        await h.Advance(TimeSpan.FromMilliseconds(100));
        ScriptValue third = await h.Await(Call(h, debounced, new IntegerValue(3)));
        await h.Advance(TimeSpan.FromMilliseconds(299));
        Assert.Empty(received);

        await h.Advance(TimeSpan.FromMilliseconds(1));

        Assert.IsType<NullValue>(first);
        Assert.IsType<NullValue>(second);
        Assert.IsType<NullValue>(third);
        Assert.Equal([3L], received);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
    }

    [Fact]
    public async Task DebouncedCallsSeparatedByTheQuietPeriodAllRun()
    {
        await using SchedulerHarness h = new();
        List<long> received = [];
        Mock<IScriptCallable> inner = new();
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>((arguments, _) =>
        {
            lock (received)
            {
                received.Add(((IntegerValue)arguments.Positional[0]).Value);
            }

            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });
        IScriptCallable debounced = Policies(h).Debounced(inner.Object, TimeSpan.FromMilliseconds(50));

        await h.Await(Call(h, debounced, new IntegerValue(1)));
        await h.Advance(TimeSpan.FromMilliseconds(50));
        await h.Await(Call(h, debounced, new IntegerValue(2)));
        await h.Advance(TimeSpan.FromMilliseconds(50));

        Assert.Equal([1L, 2L], received);
    }

    [Fact]
    public async Task DebouncedCallThatIsAlreadyRunningIsNotReplaced()
    {
        await using SchedulerHarness h = new();
        Mock<IScriptCallable> inner = new();
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>(async (arguments, token) =>
        {
            long id = ((IntegerValue)arguments.Positional[0]).Value;
            h.Note($"start {id}");
            await h.Sleep(100, token);
            h.Note($"end {id}");
            return NullValue.Instance;
        });
        IScriptCallable debounced = Policies(h).Debounced(inner.Object, TimeSpan.FromMilliseconds(10));

        await h.Await(Call(h, debounced, new IntegerValue(1)));
        await h.Advance(TimeSpan.FromMilliseconds(10));
        Assert.Equal(["start 1"], h.Log);
        await h.Await(Call(h, debounced, new IntegerValue(2)));
        await h.Advance(TimeSpan.FromMilliseconds(110));

        Assert.Equal(["start 1", "start 2", "end 1", "end 2"], h.Log);
    }

    [Fact]
    public async Task ErrorOfADebouncedCallIsReported()
    {
        await using SchedulerHarness h = new();
        Mock<IScriptCallable> inner = new();
        inner.SetupGet(callable => callable.Name).Returns("Search");
        inner.Setup(callable => callable.Invoke(It.IsAny<CallArguments>(), It.IsAny<CancellationToken>())).Returns<CallArguments, CancellationToken>((_, _) => throw ScriptException.NetworkError("offline"));
        IScriptCallable debounced = Policies(h).Debounced(inner.Object, TimeSpan.FromMilliseconds(10));

        await h.Await(Call(h, debounced));
        await h.Advance(TimeSpan.FromMilliseconds(10));

        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("debounced Search", failure.Name);
    }

    [Fact]
    public async Task ApplyWrapsByAnnotationName()
    {
        await using SchedulerHarness h = new();
        FunctionPolicies policies = Policies(h);
        IScriptCallable inner = new Mock<IScriptCallable>().Object;

        Assert.IsType<ExclusiveCallable>(policies.Apply(inner, "Exclusive", []));
        Assert.IsType<QueuedCallable>(policies.Apply(inner, "Queued", []));
        Assert.IsType<DebouncedCallable>(policies.Apply(inner, "Debounced", [DurationValue.FromTimeSpan(TimeSpan.FromMilliseconds(300))]));
        Assert.Null(policies.Apply(inner, "Pure", []));
    }

    [Fact]
    public async Task ApplyRejectsWrongArguments()
    {
        await using SchedulerHarness h = new();
        FunctionPolicies policies = Policies(h);
        IScriptCallable inner = new Mock<IScriptCallable>().Object;

        Assert.Equal("TypeError", Assert.Throws<ScriptException>(() => policies.Apply(inner, "Debounced", [])).Error.Kind.Name);
        Assert.Equal("TypeError", Assert.Throws<ScriptException>(() => policies.Apply(inner, "Debounced", [new IntegerValue(300)])).Error.Kind.Name);
        Assert.Equal("TypeError", Assert.Throws<ScriptException>(() => policies.Apply(inner, "Exclusive", [new IntegerValue(1)])).Error.Kind.Name);
    }
}
