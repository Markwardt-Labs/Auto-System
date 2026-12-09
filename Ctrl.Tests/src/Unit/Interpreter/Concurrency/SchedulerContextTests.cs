namespace Markwardt.ControlScript.Tests;

public sealed class SchedulerContextTests
{
    [Fact]
    public async Task PostRunsTheCallbackAsASliceOnTheScheduler()
    {
        await using SchedulerHarness h = new();
        bool inSlice = false;

        h.Scheduler.Context.Post(_ => inSlice = h.Scheduler.IsInSlice, null);
        await h.Settle();

        Assert.True(inSlice);
    }

    [Fact]
    public async Task SendFromAnotherThreadWaitsForTheCallbackAndRethrowsItsErrors()
    {
        await using SchedulerHarness h = new();
        bool ran = false;

        await Task.Run(() => h.Scheduler.Context.Send(_ => ran = h.Scheduler.IsInSlice, null));
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => h.Scheduler.Context.Send(_ => throw new InvalidOperationException("send failed"), null)));

        Assert.True(ran);
        Assert.Equal("send failed", error.Message);
    }

    [Fact]
    public async Task SendInsideASliceRunsInline()
    {
        await using SchedulerHarness h = new();

        await h.Run(() =>
        {
            h.Note("before");
            h.Scheduler.Context.Send(_ => h.Note("inline"), null);
            h.Note("after");
        });

        Assert.Equal(["before", "inline", "after"], h.Log);
    }

    [Fact]
    public async Task CreateCopyReturnsTheSameContext()
    {
        await using SchedulerHarness h = new();

        Assert.Same(h.Scheduler.Context, h.Scheduler.Context.CreateCopy());
    }

    [Fact]
    public async Task FactoriesCreateWorkingInstances()
    {
        await using IInstanceScheduler scheduler = new IInstanceScheduler.Factory().Create();
        using IReactiveGraph graph = new IReactiveGraph.Factory().Create(scheduler);
        IStateCell state = graph.CreateState("count", new IntegerValue(1));
        List<long> seen = [];
        graph.CreateEffect("watch", () =>
        {
            seen.Add(((IntegerValue)state.Value).Value);
            return ValueTask.CompletedTask;
        });
        await scheduler.Settle();

        await scheduler.Run(() => state.Assign(new IntegerValue(2)));
        await scheduler.Settle();

        Assert.Equal([1L, 2L], seen);
    }

    [Fact]
    public async Task DisposingAServiceCancelsIt()
    {
        await using SchedulerHarness h = new();
        ServiceRunner service = new(h.Scheduler, h.Clock, h.Graph, new ServiceOptions { Name = "Long" }, async token =>
        {
            try
            {
                await h.Sleep(1_000_000, token);
            }
            finally
            {
                h.Note("finally");
            }
        });
        service.Start();
        await h.Settle();

        service.Dispose();
        await h.Settle();

        Assert.Equal(["finally"], h.Log);
        Assert.False(await h.Run(() => service.IsRunning));
    }

    [Fact]
    public async Task OnCleanupAfterTheRunWasCleanedUpIsAValueError()
    {
        CleanupScope scope = new();
        await scope.Run(_ => { });

        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => scope.AddCleanup(() => ValueTask.CompletedTask)).Error.Kind.Name);
    }

    [Fact]
    public async Task CleanupThatThrowsDoesNotStopTheOthers()
    {
        await using SchedulerHarness h = new();
        CleanupScope scope = new();
        List<Exception> failures = [];
        scope.AddCleanup(() =>
        {
            h.Note("second");
            return ValueTask.CompletedTask;
        });
        scope.AddCleanup(() => throw new InvalidOperationException("cleanup failed"));

        await scope.Run(failures.Add);

        Assert.Equal(["second"], h.Log);
        Assert.Equal("cleanup failed", Assert.Single(failures).Message);
    }
}
