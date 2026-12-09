namespace Markwardt.ControlScript.Tests;

public sealed class InstanceSchedulerTests
{
    [Fact]
    public async Task TasksInterleaveOnlyAtSuspensionPoints()
    {
        await using SchedulerHarness h = new();
        TaskHandle first = h.Spawn(async token =>
        {
            h.Note("A1");
            h.Note("A2");
            await h.Sleep(10, token);
            h.Note("A3");
        });
        TaskHandle second = h.Spawn(async token =>
        {
            h.Note("B1");
            h.Note("B2");
            await h.Sleep(10, token);
            h.Note("B3");
        });
        await h.Settle();
        Assert.Equal(["A1", "A2", "B1", "B2"], h.Log);

        await h.Advance(TimeSpan.FromMilliseconds(10));
        await h.Await(first);
        await h.Await(second);

        Assert.Equal(["A1", "A2", "B1", "B2", "A3", "B3"], h.Log);
    }

    [Fact]
    public async Task StartedTaskFirstRunsWhenTheCallerSuspends()
    {
        await using SchedulerHarness h = new();
        TaskHandle parent = h.Spawn(async token =>
        {
            h.Note("before");
            h.Scheduler.Start(_ =>
            {
                h.Note("child");
                return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
            });
            h.Note("after start");
            await h.Sleep(10, token);
            h.Note("parent resumed");
        });
        await h.Settle();
        Assert.Equal(["before", "after start", "child"], h.Log);

        await h.Advance(TimeSpan.FromMilliseconds(10));
        await h.Await(parent);

        Assert.Equal(["before", "after start", "child", "parent resumed"], h.Log);
    }

    [Fact]
    public async Task StartedTaskFirstRunsWhenTheCallerFinishes()
    {
        await using SchedulerHarness h = new();
        TaskHandle parent = h.Start(_ =>
        {
            h.Scheduler.Start(_ =>
            {
                h.Note("child");
                return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
            });
            h.Note("parent done");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });

        await h.Await(parent);
        await h.Settle();

        Assert.Equal(["parent done", "child"], h.Log);
    }

    [Fact]
    public async Task CodeOfOneInstanceNeverRunsInParallelWithItself()
    {
        await using SchedulerHarness h = new();
        int active = 0;
        int maximum = 0;
        long total = 0;
        List<TaskHandle> tasks = [];
        for (int index = 0; index < 40; index++)
        {
            tasks.Add(h.Spawn(async token =>
            {
                for (int step = 0; step < 25; step++)
                {
                    int now = Interlocked.Increment(ref active);
                    maximum = Math.Max(maximum, now);
                    total++;
                    Thread.SpinWait(200);
                    Interlocked.Decrement(ref active);
                    await Task.Yield();
                }
            }));
        }

        Parallel.For(0, 200, _ => h.Scheduler.Post(() =>
        {
            int now = Interlocked.Increment(ref active);
            maximum = Math.Max(maximum, now);
            total++;
            Interlocked.Decrement(ref active);
        }));
        foreach (TaskHandle task in tasks)
        {
            await h.Await(task);
        }

        await h.Settle();
        Assert.Equal(1, maximum);
        Assert.Equal((40 * 25) + 200, total);
    }

    [Fact]
    public async Task DifferentInstancesRunIndependently()
    {
        await using SchedulerHarness blocked = new();
        await using SchedulerHarness free = new();
        using ManualResetEventSlim release = new();
        using ManualResetEventSlim entered = new();
        blocked.Scheduler.Post(() =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(10));
        });
        entered.Wait(TimeSpan.FromSeconds(10));

        int result = await free.Run(() => 42).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        release.Set();

        Assert.Equal(42, result);
    }

    [Fact]
    public async Task PostedWorkRunsInArrivalOrderAsSeparateSlices()
    {
        await using SchedulerHarness h = new();
        int slices = 0;
        h.Scheduler.SliceEnded += () => Interlocked.Increment(ref slices);

        for (int index = 0; index < 10; index++)
        {
            int captured = index;
            h.Scheduler.Post(() => h.Note($"item {captured}"));
        }

        await h.Settle();

        Assert.Equal(Enumerable.Range(0, 10).Select(index => $"item {index}"), h.Log);
        Assert.Equal(10, slices);
    }

    [Fact]
    public async Task IsInSliceIsTrueOnlyInsideSlices()
    {
        await using SchedulerHarness h = new();

        Assert.False(h.Scheduler.IsInSlice);
        Assert.True(await h.Run(() => h.Scheduler.IsInSlice));
        Assert.False(h.Scheduler.IsInSlice);
    }

    [Fact]
    public async Task RunFromAnotherThreadReturnsResultsAndPropagatesErrors()
    {
        await using SchedulerHarness h = new();

        Assert.Equal(7, await h.Run(() => 3 + 4));
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(async () => await h.Run<int>(() => throw new InvalidOperationException("boom")));
        Assert.Equal("boom", error.Message);
    }

    [Fact]
    public async Task CurrentTaskFlowsAcrossAwaits()
    {
        await using SchedulerHarness h = new();
        Assert.Null(h.Scheduler.CurrentTask);
        TaskHandle? before = null;
        TaskHandle? after = null;
        TaskHandle task = h.Spawn(async token =>
        {
            before = h.Scheduler.CurrentTask;
            await h.Sleep(5, token);
            after = h.Scheduler.CurrentTask;
        });
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(5));
        await h.Await(task);

        Assert.Same(task, before);
        Assert.Same(task, after);
    }

    [Fact]
    public async Task InstanceIsIdleWithoutLiveTasksAndActivities()
    {
        await using SchedulerHarness h = new();
        int idled = 0;
        h.Scheduler.Idled += () => Interlocked.Increment(ref idled);

        await h.Scheduler.WhenIdle().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(h.Scheduler.IsIdle);

        TaskHandle task = h.Spawn(async token => await h.Sleep(100, token));
        await h.Settle();
        Assert.False(h.Scheduler.IsIdle);
        Assert.Equal(1, h.Scheduler.LiveTaskCount);
        Assert.Equal(0, idled);

        await h.Advance(TimeSpan.FromMilliseconds(100));
        await h.Await(task);
        await h.Scheduler.WhenIdle().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(h.Scheduler.IsIdle);
        Assert.Equal(1, idled);
    }

    [Fact]
    public async Task ActivitiesKeepTheInstanceFromGoingIdle()
    {
        await using SchedulerHarness h = new();
        IDisposable activity = h.Scheduler.KeepAlive("timer");
        await h.Settle();
        Assert.False(h.Scheduler.IsIdle);
        Assert.Equal(1, h.Scheduler.ActivityCount);

        Task idle = h.Scheduler.WhenIdle().AsTask();
        await Task.Delay(50);
        Assert.False(idle.IsCompleted);

        activity.Dispose();
        await idle.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(h.Scheduler.IsIdle);
        Assert.Equal(0, h.Scheduler.ActivityCount);
    }

    [Fact]
    public async Task ShutdownCancelsEverythingAndRunsFinallyBlocks()
    {
        await using SchedulerHarness h = new();
        TaskHandle first = h.Spawn(async token =>
        {
            try
            {
                await h.Sleep(1000, token);
            }
            finally
            {
                h.Note("first finally");
            }
        });
        TaskHandle second = h.Spawn(async token =>
        {
            try
            {
                await h.Sleep(2000, token);
            }
            finally
            {
                h.Note("second finally");
            }
        });
        await h.Settle();

        await h.Scheduler.Shutdown();

        Assert.Equal(TaskState.Cancelled, first.State);
        Assert.Equal(TaskState.Cancelled, second.State);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
        Assert.Contains("first finally", h.Log);
        Assert.Contains("second finally", h.Log);
    }

    [Fact]
    public async Task TasksStartedAfterShutdownBeginsAreCancelledAtOnce()
    {
        await using SchedulerHarness h = new();
        await h.Scheduler.Shutdown();

        TaskHandle late = h.Start(_ =>
        {
            h.Note("ran");
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });
        await h.Settle();

        Assert.Equal(TaskState.Cancelled, late.State);
        Assert.Empty(h.Log);
    }

    [Fact]
    public async Task ShutdownAbandonsTasksThatIgnoreCancellation()
    {
        await using SchedulerHarness h = new();
        TaskHandle stuck = h.Spawn(async _ => await new TaskCompletionSource().Task);
        await h.Settle();

        await h.Scheduler.Shutdown(TimeSpan.FromMilliseconds(100)).AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(TaskState.Cancelled, stuck.State);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
    }

    [Fact]
    public async Task UnobservedFailureIsReportedButObservedAndCancelledOnesAreNot()
    {
        await using SchedulerHarness h = new();
        TaskHandle unobserved = h.Start(_ => throw ScriptException.UserError("unobserved"), "loud");
        TaskHandle observed = h.Start(
            async token =>
            {
                await h.Sleep(5, token);
                throw ScriptException.UserError("observed");
            },
            "quiet");
        Task waiting = observed.Wait().AsTask();
        TaskHandle cancelled = h.Spawn(async token => await h.Sleep(1000, token), "stopped");
        await h.Settle();
        cancelled.Cancel();
        await h.Advance(TimeSpan.FromMilliseconds(5));
        await h.Settle();
        await Assert.ThrowsAsync<ScriptException>(() => waiting);

        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("loud", failure.Name);
        Assert.Same(unobserved, failure.Handle);
    }

    [Fact]
    public async Task ReportFailureRaisesTheFailedEvent()
    {
        await using SchedulerHarness h = new();

        h.Scheduler.ReportFailure("timer Tick", new InvalidOperationException("oops"));

        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("timer Tick", failure.Name);
        Assert.Null(failure.Handle);
    }

    [Fact]
    public async Task ExceptionEscapingAPostedCallbackIsReportedAndTheSchedulerKeepsRunning()
    {
        await using SchedulerHarness h = new();

        h.Scheduler.Post(() => throw new InvalidOperationException("bad callback"));
        h.Scheduler.Post(() => h.Note("still running"));
        await h.Settle();

        Assert.Equal(["still running"], h.Log);
        Assert.Contains(h.Failures, failure => failure.Error.Message == "bad callback");
    }

    [Fact]
    public async Task ContextCompletionResumesAwaitersAsTheirOwnSlice()
    {
        await using SchedulerHarness h = new();
        Gate gate = new();
        TaskHandle waiter = h.Spawn(async _ =>
        {
            await gate.Wait();
            h.Note("waiter resumed");
        });
        await h.Settle();

        await h.Run(() =>
        {
            gate.Open();
            h.Note("opener continues");
        });
        await h.Settle();
        await h.Await(waiter);

        Assert.Equal(["opener continues", "waiter resumed"], h.Log);
    }

    [Fact]
    public async Task EverySliceRunsOnOneNamedBackgroundThreadOutsideThePool()
    {
        await using SchedulerHarness h = new();

        Thread first = await h.Run(() => Thread.CurrentThread);
        TaskHandle task = h.Spawn(async token =>
        {
            h.Note(Thread.CurrentThread.ManagedThreadId.ToString());
            await h.Sleep(5, token);
            h.Note(Thread.CurrentThread.ManagedThreadId.ToString());
        });
        await h.Settle();
        await h.Advance(TimeSpan.FromMilliseconds(5));
        await h.Await(task);
        Thread last = await h.Run(() => Thread.CurrentThread);

        Assert.Same(first, last);
        Assert.Equal("ctrl-instance", first.Name);
        Assert.True(first.IsBackground);
        Assert.False(first.IsThreadPoolThread);
        Assert.All(h.Log, id => Assert.Equal(first.ManagedThreadId.ToString(), id));
    }

    [Fact]
    public async Task NoThreadStartsBeforeTheFirstWork()
    {
        InstanceScheduler scheduler = new();

        Assert.False(scheduler.IsInSlice);
        Thread thread = await scheduler.Run(() => Thread.CurrentThread);
        await scheduler.DisposeAsync();

        Assert.True(thread.Join(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task DisposeEndsTheThreadAndLaterWorkStartsANewOne()
    {
        InstanceScheduler scheduler = new();
        Thread first = await scheduler.Run(() => Thread.CurrentThread);

        await scheduler.DisposeAsync();
        Assert.True(first.Join(TimeSpan.FromSeconds(5)));
        Thread second = await scheduler.Run(() => Thread.CurrentThread);
        await scheduler.DisposeAsync();

        Assert.NotSame(first, second);
        Assert.True(second.Join(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task ThousandsOfDisposedSchedulersLeaveNoThreadsBehind()
    {
        List<Thread> threads = [];
        for (int index = 0; index < 300; index++)
        {
            InstanceScheduler scheduler = new();
            threads.Add(await scheduler.Run(() => Thread.CurrentThread));
            await scheduler.DisposeAsync();
        }

        Assert.All(threads, thread => Assert.True(thread.Join(TimeSpan.FromSeconds(5))));
    }

    [Fact]
    public async Task AbandonedSchedulersEndTheirThreadAfterAShortIdlePeriod()
    {
        InstanceScheduler scheduler = new(TimeSpan.FromMilliseconds(20));
        Thread thread = await scheduler.Run(() => Thread.CurrentThread);

        Assert.True(thread.Join(TimeSpan.FromSeconds(10)));
        Thread second = await scheduler.Run(() => Thread.CurrentThread);

        Assert.NotSame(thread, second);
        await scheduler.DisposeAsync();
    }

    [Fact]
    [Trait("Category", "Slow")]
    public async Task WorkPostedWhileTheThreadWindsDownIsNeverLost()
    {
        InstanceScheduler scheduler = new(TimeSpan.FromMilliseconds(5));
        int ran = 0;
        for (int round = 0; round < 200; round++)
        {
            await scheduler.Run(() => Interlocked.Increment(ref ran));
            await Task.Delay(round % 3);
            scheduler.Post(() => Interlocked.Increment(ref ran));
            await Task.Delay(4 + (round % 3));
        }

        await scheduler.Settle().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        await scheduler.DisposeAsync();

        Assert.Equal(400, ran);
    }
}
