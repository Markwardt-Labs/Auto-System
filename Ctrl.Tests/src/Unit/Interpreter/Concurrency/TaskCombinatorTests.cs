namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class TaskCombinatorTests
{
    private TaskHandle Work(SchedulerHarness h, string name, int milliseconds, long result, string? failure = null)
        => h.Scheduler.Start(
            async token =>
            {
                try
                {
                    await h.Sleep(milliseconds, token);
                    h.Note($"{name} done");
                    return failure is null ? new IntegerValue(result) : throw ScriptException.UserError(failure);
                }
                catch (OperationCanceledException)
                {
                    h.Note($"{name} cancelled");
                    throw;
                }
                finally
                {
                    h.Note($"{name} finally");
                }
            },
            name);

    private TaskCombinators Combinators(SchedulerHarness h)
        => new(h.Scheduler, h.Clock);

    [Fact]
    public async Task AllReturnsResultsInOrderRegardlessOfCompletionOrder()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        TaskHandle main = h.Start(async token =>
        {
            List<TaskHandle> tasks = [Work(h, "a", 30, 1), Work(h, "b", 10, 2), Work(h, "c", 20, 3)];
            return await combinators.All(tasks, token);
        });
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(30));
        ListValue results = (ListValue)await h.Await(main);

        Assert.Equal([1L, 2L, 3L], results.Items.Select(item => ((IntegerValue)item).Value));
    }

    [Fact]
    public async Task AllWithNoTasksReturnsAnEmptyList()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);

        ListValue results = await h.Run(() => combinators.All([]).AsTask().GetAwaiter().GetResult());

        Assert.Equal(0, results.Count);
    }

    [Fact]
    public async Task AllRethrowsTheFirstFailureAfterCancellingAndWaitingForTheRest()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        TaskHandle main = h.Start(async token =>
        {
            List<TaskHandle> tasks = [Work(h, "slow", 1000, 1), Work(h, "bad", 10, 2, "exploded"), Work(h, "medium", 500, 3)];
            try
            {
                return await combinators.All(tasks, token);
            }
            finally
            {
                h.Note("caller finally");
            }
        });
        Task<ScriptValue> waiting = main.Wait().AsTask();
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(10));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(() => waiting);

        Assert.Equal("UserError", error.Error.Kind.Name);
        Assert.Equal("exploded", error.Message);
        Assert.Contains("slow cancelled", h.Log);
        Assert.Contains("medium cancelled", h.Log);
        Assert.True(h.Log.IndexOf("slow finally") < h.Log.IndexOf("caller finally"));
        Assert.True(h.Log.IndexOf("medium finally") < h.Log.IndexOf("caller finally"));
        Assert.DoesNotContain("slow done", h.Log);
        Assert.Empty(h.Failures);
    }

    [Fact]
    public async Task AllThrowsCancelledErrorWhenATaskWasCancelled()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        TaskHandle main = h.Start(async token =>
        {
            TaskHandle victim = Work(h, "victim", 1000, 1);
            TaskHandle other = Work(h, "other", 1000, 2);
            h.Scheduler.Start(_ =>
            {
                victim.Cancel();
                return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
            });
            return await combinators.All([victim, other], token);
        });

        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(main));

        Assert.Equal("CancelledError", error.Error.Kind.Name);
        Assert.Contains("other cancelled", h.Log);
    }

    [Fact]
    public async Task FirstReturnsTheFirstSuccessAndIgnoresEarlierFailures()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        TaskHandle main = h.Start(async token =>
        {
            List<TaskHandle> tasks = [Work(h, "fails", 5, 0, "early failure"), Work(h, "winner", 20, 7), Work(h, "loser", 1000, 9)];
            return await combinators.First(tasks, token);
        });
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(20));

        Assert.Equal(7, ((IntegerValue)await h.Await(main)).Value);
        Assert.Contains("loser cancelled", h.Log);
        Assert.Contains("loser finally", h.Log);
        Assert.DoesNotContain("loser done", h.Log);
        Assert.Empty(h.Failures);
    }

    [Fact]
    public async Task FirstRethrowsTheLastErrorWhenEveryTaskFails()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        TaskHandle main = h.Start(async token =>
        {
            List<TaskHandle> tasks = [Work(h, "one", 5, 0, "first error"), Work(h, "two", 15, 0, "last error"), Work(h, "three", 10, 0, "middle error")];
            return await combinators.First(tasks, token);
        });
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(15));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(main));

        Assert.Equal("last error", error.Message);
    }

    [Fact]
    public async Task FirstWithNoTasksIsAValueError()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        TaskHandle main = h.Start(async token => await combinators.First([], token));

        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(main));

        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task SelectReturnsResultsInOrderAndHonorsMaximumConcurrency()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        int running = 0;
        int peak = 0;
        NativeCallable action = new("work", async (arguments, token) =>
        {
            int now = Interlocked.Increment(ref running);
            peak = Math.Max(peak, now);
            long item = ((IntegerValue)arguments.Positional[0]).Value;
            await h.Sleep(10, token);
            Interlocked.Decrement(ref running);
            return new IntegerValue(item * 10);
        });
        ListValue items = ListValue.Of(Enumerable.Range(1, 6).Select(number => (ScriptValue)new IntegerValue(number)));
        TaskHandle main = h.Start(async token => await combinators.Select(items.Items, action, 2, token));
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(30));
        ListValue results = (ListValue)await h.Await(main);

        Assert.Equal([10L, 20L, 30L, 40L, 50L, 60L], results.Items.Select(item => ((IntegerValue)item).Value));
        Assert.Equal(2, peak);
    }

    [Fact]
    public async Task SelectPassesTheIndexAsTheSecondArgument()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        NativeCallable action = new("work", (arguments, _) => ValueTask.FromResult<ScriptValue>(new IntegerValue(((IntegerValue)arguments.Positional[1]).Value)));
        TaskHandle main = h.Start(async token => await combinators.Select([new StringValue("a"), new StringValue("b")], action, 4, token));

        ListValue results = (ListValue)await h.Await(main);

        Assert.Equal([0L, 1L], results.Items.Select(item => ((IntegerValue)item).Value));
    }

    [Fact]
    public async Task SelectFirstFailureCancelsRunningCallsAndStopsStartingNewOnes()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        List<long> started = [];
        NativeCallable action = new("work", async (arguments, token) =>
        {
            long item = ((IntegerValue)arguments.Positional[0]).Value;
            lock (started)
            {
                started.Add(item);
            }

            try
            {
                await h.Sleep(item == 2 ? 10 : 1000, token);
                return item == 2 ? throw ScriptException.UserError("item 2 failed") : new IntegerValue(item);
            }
            finally
            {
                h.Note($"item {item} finally");
            }
        });
        ListValue items = ListValue.Of(Enumerable.Range(1, 5).Select(number => (ScriptValue)new IntegerValue(number)));
        TaskHandle main = h.Start(async token => await combinators.Select(items.Items, action, 2, token));
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(10));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(main));

        Assert.Equal("item 2 failed", error.Message);
        Assert.Equal([1L, 2L], started);
        Assert.Contains("item 1 finally", h.Log);
        Assert.Contains("item 2 finally", h.Log);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
    }

    [Fact]
    public async Task SelectRejectsNonPositiveConcurrency()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        NativeCallable action = new("work", (_, _) => ValueTask.FromResult<ScriptValue>(NullValue.Instance));
        TaskHandle main = h.Start(async token => await combinators.Select([new IntegerValue(1)], action, 0, token));

        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(main));

        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task WithTimeoutReturnsTheResultWhenTheActionFinishesInTime()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        NativeCallable action = new("work", async (_, token) =>
        {
            await h.Sleep(10, token);
            return new StringValue("in time");
        });
        TaskHandle main = h.Start(async token => await combinators.WithTimeout(TimeSpan.FromMilliseconds(100), action, token));
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(10));

        Assert.Equal("in time", ((StringValue)await h.Await(main)).Text);
        await h.Settle();
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
        Assert.Equal(0, h.Clock.WaiterCount);
    }

    [Fact]
    public async Task WithTimeoutCancelsTheActionAndEverythingItStartedThenThrowsTimeoutError()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        NativeCallable action = new("work", async (_, token) =>
        {
            try
            {
                h.Scheduler.Start(async childToken =>
                {
                    try
                    {
                        await h.Sleep(10_000, childToken);
                        return NullValue.Instance;
                    }
                    finally
                    {
                        h.Note("child finally");
                    }
                });
                await h.Sleep(10_000, token);
                return NullValue.Instance;
            }
            finally
            {
                h.Note("action finally");
            }
        });
        TaskHandle main = h.Start(async token =>
        {
            try
            {
                return await combinators.WithTimeout(TimeSpan.FromSeconds(5), action, token);
            }
            catch (ScriptException exception)
            {
                h.Note($"caught {exception.Error.Kind.Name}");
                throw;
            }
        });
        await h.Settle();

        await h.Advance(TimeSpan.FromSeconds(5));
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(main));

        Assert.Equal("TimeoutError", error.Error.Kind.Name);
        Assert.Equal(["child finally", "action finally", "caught TimeoutError"], h.Log);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
    }

    [Fact]
    public async Task WithTimeoutPassesTheFailureOfTheActionThrough()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        NativeCallable action = new("work", (_, _) => throw ScriptException.NotFoundError("nothing there"));
        TaskHandle main = h.Start(async token => await combinators.WithTimeout(TimeSpan.FromSeconds(5), action, token));

        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(main));

        Assert.Equal("NotFoundError", error.Error.Kind.Name);
        await h.Settle();
        Assert.Equal(0, h.Clock.WaiterCount);
    }

    [Fact]
    public async Task CancellingTheCallerCancelsTheTimeoutActionAndTimer()
    {
        await using SchedulerHarness h = new();
        TaskCombinators combinators = Combinators(h);
        NativeCallable action = new("work", async (_, token) =>
        {
            try
            {
                await h.Sleep(10_000, token);
                return NullValue.Instance;
            }
            finally
            {
                h.Note("action finally");
            }
        });
        TaskHandle main = h.Start(async token => await combinators.WithTimeout(TimeSpan.FromSeconds(5), action, token));
        await h.Settle();

        main.Cancel();
        await h.Settle();

        Assert.Equal(TaskState.Cancelled, main.State);
        Assert.Equal(["action finally"], h.Log);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
        Assert.Equal(0, h.Clock.WaiterCount);
    }
}
