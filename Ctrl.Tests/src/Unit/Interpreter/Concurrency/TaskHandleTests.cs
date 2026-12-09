namespace Markwardt.ControlScript.Tests;

public sealed class TaskHandleTests
{
    [Fact]
    public async Task WaitReturnsTheResult()
    {
        await using SchedulerHarness h = new();
        TaskHandle task = h.Start(async token =>
        {
            await h.Sleep(10, token);
            return new IntegerValue(42);
        });
        Task<ScriptValue> waiting = task.Wait().AsTask();
        await h.Settle();
        Assert.False(task.IsCompleted);

        await h.Advance(TimeSpan.FromMilliseconds(10));

        Assert.Equal(42, ((IntegerValue)await waiting).Value);
        Assert.True(task.IsCompleted);
        Assert.Equal(TaskState.Succeeded, task.State);
        Assert.Equal(42, ((IntegerValue)task.Result).Value);
    }

    [Fact]
    public async Task WaitRethrowsTheErrorOfAFailedTask()
    {
        await using SchedulerHarness h = new();
        TaskHandle task = h.Start(_ => throw ScriptException.Of("NotFoundError", "missing"));

        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(task));

        Assert.Equal("NotFoundError", error.Error.Kind.Name);
        Assert.Equal(TaskState.Failed, task.State);
        Assert.Equal("NotFoundError", Assert.Throws<ScriptException>(() => task.Result).Error.Kind.Name);
    }

    [Fact]
    public async Task ResultOfAnUnfinishedTaskIsAValueError()
    {
        await using SchedulerHarness h = new();
        TaskHandle task = h.Spawn(async token => await h.Sleep(10, token));
        await h.Settle();

        ScriptException error = Assert.Throws<ScriptException>(() => task.Result);

        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task CancelStopsASuspendedTaskAtItsSuspensionPointAndRunsFinally()
    {
        await using SchedulerHarness h = new();
        TaskHandle task = h.Spawn(async token =>
        {
            try
            {
                h.Note("start");
                await h.Sleep(100, token);
                h.Note("not reached");
            }
            finally
            {
                h.Note("finally");
            }
        });
        await h.Settle();

        task.Cancel();
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(task));

        Assert.Equal("CancelledError", error.Error.Kind.Name);
        Assert.Equal(TaskState.Cancelled, task.State);
        Assert.True(task.IsCancellationRequested);
        Assert.Equal(["start", "finally"], h.Log);
    }

    [Fact]
    public async Task CancelBeforeTheFirstSliceMeansTheBodyNeverRuns()
    {
        await using SchedulerHarness h = new();

        TaskHandle task = await h.Run(() =>
        {
            TaskHandle started = h.Scheduler.Start(_ =>
            {
                h.Note("ran");
                return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
            });
            started.Cancel();
            return started;
        });
        await h.Settle();

        Assert.Equal(TaskState.Cancelled, task.State);
        Assert.Empty(h.Log);
    }

    [Fact]
    public async Task CancellingATaskCancelsTheTasksItStartedAndFinallyBlocksRun()
    {
        await using SchedulerHarness h = new();
        TaskHandle? child = null;
        TaskHandle? grandchild = null;
        TaskHandle parent = h.Spawn(async token =>
        {
            try
            {
                child = h.Child(async childToken =>
                {
                    try
                    {
                        grandchild = h.Child(async grandToken =>
                        {
                            try
                            {
                                await h.Sleep(1000, grandToken);
                            }
                            finally
                            {
                                h.Note("grandchild finally");
                            }
                        });
                        await h.Sleep(1000, childToken);
                    }
                    finally
                    {
                        h.Note("child finally");
                    }
                });
                await h.Sleep(1000, token);
            }
            finally
            {
                h.Note("parent finally");
            }
        });
        await h.Settle();
        Assert.NotNull(child);
        Assert.NotNull(grandchild);

        parent.Cancel();
        await h.Settle();

        Assert.Equal(["grandchild finally", "child finally", "parent finally"], h.Log);
        Assert.Equal(TaskState.Cancelled, parent.State);
        Assert.Equal(TaskState.Cancelled, child!.State);
        Assert.Equal(TaskState.Cancelled, grandchild!.State);
    }

    [Fact]
    public async Task ChildKeepsRunningWhenItsParentFinishes()
    {
        await using SchedulerHarness h = new();
        TaskHandle? child = null;
        TaskHandle parent = h.Start(_ =>
        {
            child = h.Child(async token =>
            {
                await h.Sleep(10, token);
                h.Note("child done");
            });
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        });
        await h.Await(parent);
        await h.Settle();

        await h.Advance(TimeSpan.FromMilliseconds(10));
        await h.Await(child!);

        Assert.Equal(["child done"], h.Log);
    }

    [Fact]
    public async Task DetachedTaskIsNotCancelledWithItsParent()
    {
        await using SchedulerHarness h = new();
        TaskHandle? detached = null;
        TaskHandle parent = h.Spawn(async token =>
        {
            detached = h.Child(
                async detachedToken =>
                {
                    await h.Sleep(10, detachedToken);
                    h.Note("detached done");
                },
                "detached",
                detached: true);
            await h.Sleep(1000, token);
        });
        await h.Settle();

        parent.Cancel();
        await h.Advance(TimeSpan.FromMilliseconds(10));
        await h.Await(detached!);

        Assert.Equal(TaskState.Cancelled, parent.State);
        Assert.Equal(["detached done"], h.Log);
    }

    [Fact]
    public async Task CancellingTheWaiterDoesNotCancelTheTask()
    {
        await using SchedulerHarness h = new();
        TaskHandle worker = h.Spawn(async token => await h.Sleep(50, token));
        await h.Settle();
        using CancellationTokenSource waiterCancel = new();

        Task<ScriptValue> waiting = worker.Wait(waiterCancel.Token).AsTask();
        waiterCancel.Cancel();
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(() => waiting);
        await h.Advance(TimeSpan.FromMilliseconds(50));
        await h.Await(worker);

        Assert.Equal("CancelledError", error.Error.Kind.Name);
        Assert.Equal(TaskState.Succeeded, worker.State);
    }

    [Fact]
    public async Task TaskCannotWaitForItself()
    {
        await using SchedulerHarness h = new();
        TaskHandle? self = null;
        TaskHandle task = await h.Run(() =>
        {
            self = h.Start(async _ =>
            {
                await self!.Wait();
                return NullValue.Instance;
            });
            return self;
        });

        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(task));

        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task WaitingForACancelledTaskThrowsCancelledErrorInTheWaitingTask()
    {
        await using SchedulerHarness h = new();
        TaskHandle worker = h.Spawn(async token => await h.Sleep(1000, token));
        TaskHandle waiter = h.Start(async _ =>
        {
            try
            {
                await worker.Wait();
                return new StringValue("finished");
            }
            catch (ScriptException exception)
            {
                return new StringValue(exception.Error.Kind.Name);
            }
        });
        await h.Settle();

        worker.Cancel();

        Assert.Equal("CancelledError", ((StringValue)await h.Await(waiter)).Text);
    }

    [Fact]
    public async Task TaskThatSwallowsCancellationCompletesNormally()
    {
        await using SchedulerHarness h = new();
        TaskHandle task = h.Start(async token =>
        {
            try
            {
                await h.Sleep(1000, token);
                return new StringValue("slept");
            }
            catch (OperationCanceledException)
            {
                return new StringValue("recovered");
            }
        });
        await h.Settle();

        task.Cancel();

        Assert.Equal("recovered", ((StringValue)await h.Await(task)).Text);
        Assert.Equal(TaskState.Succeeded, task.State);
    }

    [Fact]
    public async Task CancelledErrorThrownByATaskThatWasNotCancelledIsAFailure()
    {
        await using SchedulerHarness h = new();
        TaskHandle task = h.Start(_ => throw ScriptException.CancelledError("gave up"));

        await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(task));

        Assert.Equal(TaskState.Failed, task.State);
    }

    [Fact]
    public async Task OnFinishedCallbackRunsImmediatelyForFinishedTasksAndOnCompletionOtherwise()
    {
        await using SchedulerHarness h = new();
        TaskHandle task = h.Spawn(async token => await h.Sleep(10, token));
        await h.Settle();
        int calls = 0;
        task.OnFinished(_ => Interlocked.Increment(ref calls));
        Assert.Equal(0, calls);

        await h.Advance(TimeSpan.FromMilliseconds(10));
        task.OnFinished(_ => Interlocked.Increment(ref calls));

        Assert.Equal(2, calls);
    }
}
