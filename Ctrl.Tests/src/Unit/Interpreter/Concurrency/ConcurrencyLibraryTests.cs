namespace Markwardt.ControlScript.Tests;

public sealed class ConcurrencyLibraryTests
{
    private IBuiltinRegistry Registry(SchedulerHarness h)
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        new ConcurrencyLibrary(h.Scheduler, h.Graph, new TaskCombinators(h.Scheduler, h.Clock)).Register(registry);
        return registry;
    }

    private async ValueTask<ScriptValue> Call(IBuiltinRegistry registry, string name, ScriptValue[] arguments, CancellationToken cancellation = default)
    {
        BuiltinFunction function = registry.FindFunction("Task", name) ?? throw new InvalidOperationException(name);
        return await function.Implementation(function.Bind(null, CallArguments.Of(arguments)), cancellation);
    }

    private async ValueTask<ScriptValue> CallMethod(IBuiltinRegistry registry, ScriptValue receiver, string name, CancellationToken cancellation = default)
    {
        BuiltinFunction function = registry.FindMethod("Task", name) ?? throw new InvalidOperationException(name);
        return await function.Implementation(function.Bind(receiver, CallArguments.Empty), cancellation);
    }

    private FunctionValue Function(Func<CallArguments, CancellationToken, ValueTask<ScriptValue>> body)
        => new(new NativeCallable("work", body));

    [Fact]
    public async Task RegisteredSignaturesMatchTheLibraryDocumentation()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = Registry(h);

        Assert.Equal("Task.Start(action, ...arguments)", registry.FindFunction("Task", "Start")!.Signature);
        Assert.Equal("Task.All(tasks)", registry.FindFunction("Task", "All")!.Signature);
        Assert.Equal("Task.Select(items, action, maximumConcurrency = 4)", registry.FindFunction("Task", "Select")!.Signature);
        Assert.Equal("Task.First(tasks)", registry.FindFunction("Task", "First")!.Signature);
        Assert.Equal("Task.WithTimeout(limit, action)", registry.FindFunction("Task", "WithTimeout")!.Signature);
        Assert.True(registry.FindFunction("Task", "All")!.Suspends);
        Assert.False(registry.FindFunction("Task", "Start")!.Suspends);
        Assert.True(registry.FindMethod("Task", "Wait")!.Suspends);
        Assert.NotNull(registry.FindMethod("Task", "Cancel"));
        Assert.NotNull(registry.FindInstanceProperty("Task", "IsCompleted"));
        Assert.NotNull(registry.FindInstanceProperty("Task", "Result"));
        Assert.Contains("Task", registry.Namespaces);
    }

    [Fact]
    public async Task StartPassesArgumentsAndReturnsAHandleThatCanBeWaitedFor()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = Registry(h);
        FunctionValue add = Function((arguments, _) => ValueTask.FromResult<ScriptValue>(new IntegerValue(((IntegerValue)arguments.Positional[0]).Value + ((IntegerValue)arguments.Positional[1]).Value)));

        TaskHandle main = h.Start(async token =>
        {
            ScriptValue handle = await Call(registry, "Start", [add, new IntegerValue(2), new IntegerValue(3)], token);
            h.Note($"started {handle.TypeName}");
            return await CallMethod(registry, handle, "Wait", token);
        });

        Assert.Equal(5, ((IntegerValue)await h.Await(main)).Value);
        Assert.Equal(["started Task"], h.Log);
    }

    [Fact]
    public async Task HandlePropertiesAndCancelAreAvailable()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = Registry(h);
        TaskHandle worker = h.Start(async token =>
        {
            await h.Sleep(1000, token);
            return new IntegerValue(1);
        });
        await h.Settle();
        BuiltinProperty isCompleted = registry.FindInstanceProperty("Task", "IsCompleted")!;
        BuiltinProperty result = registry.FindInstanceProperty("Task", "Result")!;
        Assert.False(((BooleanValue)isCompleted.Getter(worker)).Value);
        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => result.Getter(worker)).Error.Kind.Name);

        await CallMethod(registry, worker, "Cancel", default);
        await h.Settle();

        Assert.True(((BooleanValue)isCompleted.Getter(worker)).Value);
        Assert.Equal("CancelledError", Assert.Throws<ScriptException>(() => result.Getter(worker)).Error.Kind.Name);
    }

    [Fact]
    public async Task AllFirstSelectAndWithTimeoutWorkThroughTheRegistry()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = Registry(h);
        FunctionValue slow = Function(async (arguments, token) =>
        {
            long id = ((IntegerValue)arguments.Positional[0]).Value;
            await h.Sleep((int)(id * 10), token);
            return new IntegerValue(id);
        });
        TaskHandle main = h.Start(async token =>
        {
            ListValue handles = ListValue.Of([
                await Call(registry, "Start", [slow, new IntegerValue(3)], token),
                await Call(registry, "Start", [slow, new IntegerValue(1)], token),
                await Call(registry, "Start", [slow, new IntegerValue(2)], token)]);
            ListValue all = (ListValue)await Call(registry, "All", [handles], token);
            ScriptValue first = await Call(registry, "First", [ListValue.Of([await Call(registry, "Start", [slow, new IntegerValue(9)], token), await Call(registry, "Start", [slow, new IntegerValue(4)], token)])], token);
            ListValue selected = (ListValue)await Call(registry, "Select", [ListValue.Of([new IntegerValue(2), new IntegerValue(1)]), slow], token);
            ScriptValue timed = await Call(registry, "WithTimeout", [DurationValue.FromTimeSpan(TimeSpan.FromSeconds(1)), Function((_, _) => ValueTask.FromResult<ScriptValue>(new StringValue("fast")))], token);
            return ListValue.Of([all, first, selected, timed]);
        });
        await h.Settle();

        for (int step = 0; step < 20; step++)
        {
            await h.Advance(TimeSpan.FromMilliseconds(10));
        }

        ListValue results = (ListValue)await h.Await(main);
        Assert.Equal([3L, 1L, 2L], ((ListValue)results[0]).Items.Select(item => ((IntegerValue)item).Value));
        Assert.Equal(4, ((IntegerValue)results[1]).Value);
        Assert.Equal([2L, 1L], ((ListValue)results[2]).Items.Select(item => ((IntegerValue)item).Value));
        Assert.Equal("fast", ((StringValue)results[3]).Text);
    }

    [Fact]
    public async Task WithTimeoutThrowsTimeoutErrorThroughTheRegistry()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = Registry(h);
        FunctionValue hang = Function(async (_, token) =>
        {
            await h.Sleep(1_000_000, token);
            return NullValue.Instance;
        });
        TaskHandle main = h.Start(async token => await Call(registry, "WithTimeout", [DurationValue.FromTimeSpan(TimeSpan.FromSeconds(2)), hang], token));
        Task<ScriptValue> waiting = main.Wait().AsTask();
        await h.Settle();

        await h.Advance(TimeSpan.FromSeconds(2));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(() => waiting);

        Assert.Equal("TimeoutError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task AllRejectsAListThatHoldsSomethingOtherThanTasks()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = Registry(h);

        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Call(registry, "All", [ListValue.Of([new IntegerValue(1)])], default));

        Assert.Equal("TypeError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task StartingATaskOrSuspendingInsideABindingThrowsValueError()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = Registry(h);
        FunctionValue noop = Function((_, _) => ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        IDerivedCell starts = h.Graph.CreateDerived("starts", () => Call(registry, "Start", [noop], default).AsTask().GetAwaiter().GetResult());
        IDerivedCell waits = h.Graph.CreateDerived("waits", () => Call(registry, "All", [new ListValue()], default).AsTask().GetAwaiter().GetResult());
        TaskHandle finished = h.Start(_ => ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        await h.Await(finished);
        IDerivedCell waitsForTask = h.Graph.CreateDerived("waitsForTask", () => CallMethod(registry, finished, "Wait", default).AsTask().GetAwaiter().GetResult());

        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => starts.Value).Error.Kind.Name);
        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => waits.Value).Error.Kind.Name);
        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => waitsForTask.Value).Error.Kind.Name);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
    }

    [Fact]
    public async Task TimeSleepFromTheTimeLibraryRunsOnTheVirtualClock()
    {
        await using SchedulerHarness h = new();
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        new TimeLibrary(h.Clock).Register(registry);
        BuiltinFunction sleep = registry.FindFunction("Time", "Sleep")!;
        TaskHandle main = h.Start(async token =>
        {
            await sleep.Implementation(sleep.Bind(null, CallArguments.Of(DurationValue.FromTimeSpan(TimeSpan.FromSeconds(3)))), token);
            h.Note($"woke at {h.Clock.Monotonic.TotalSeconds}");
            return NullValue.Instance;
        });
        await h.Settle();
        Assert.Empty(h.Log);

        main.Cancel();
        await h.Settle();

        Assert.Equal(TaskState.Cancelled, main.State);
        Assert.Equal(0, h.Clock.WaiterCount);
    }
}
