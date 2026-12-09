namespace Markwardt.ControlScript.Tests;

public sealed class TimerControllerTests
{
    private TimerController Timer(SchedulerHarness h, TimerOptions options, Func<CancellationToken, ValueTask>? tick = null)
        => new(h.Scheduler, h.Clock, h.Graph, options, tick ?? (_ =>
        {
            h.Note($"tick {h.Clock.Monotonic.TotalSeconds}");
            return ValueTask.CompletedTask;
        }));

    [Fact]
    public async Task EveryTimerTicksOncePerIntervalAndStopsWhenStopped()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Tick", Interval = TimeSpan.FromSeconds(1) });

        timer.Launch();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(["tick 1", "tick 2", "tick 3"], h.Log);
        Assert.True(await h.Run(() => timer.IsRunning));

        timer.Stop();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(3, h.Log.Count);
        Assert.False(await h.Run(() => timer.IsRunning));
    }

    [Fact]
    public async Task AfterTimerFiresOnceAndThenStops()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Reminder", Interval = TimeSpan.FromSeconds(5), Repeats = false });

        timer.Launch();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(4));
        Assert.Empty(h.Log);
        await h.Advance(TimeSpan.FromSeconds(1));
        await h.Advance(TimeSpan.FromSeconds(20));

        Assert.Equal(["tick 5"], h.Log);
        Assert.False(await h.Run(() => timer.IsRunning));
        Assert.True(h.Scheduler.IsIdle);
    }

    [Fact]
    public async Task PausedTimerStaysStoppedUntilStarted()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Reminder", Interval = TimeSpan.FromSeconds(1), Paused = true });

        timer.Launch();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(3));
        Assert.Empty(h.Log);
        Assert.False(await h.Run(() => timer.IsRunning));

        timer.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(["tick 4", "tick 5"], h.Log);
    }

    [Fact]
    public async Task TickStillRunningWhenTheNextIsDueIsSkippedNotQueued()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(
            h,
            new TimerOptions { Name = "Slow", Interval = TimeSpan.FromSeconds(1) },
            async token =>
            {
                h.Note($"start {h.Clock.Monotonic.TotalSeconds}");
                await h.Clock.Sleep(TimeSpan.FromMilliseconds(2500), token);
                h.Note($"end {h.Clock.Monotonic.TotalSeconds}");
            });

        timer.Launch();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(7));

        Assert.Equal(["start 1", "end 3.5", "start 4", "end 6.5", "start 7"], h.Log);
        Assert.Equal(4, timer.SkippedTicks);
    }

    [Fact]
    public async Task IsRunningIsReactive()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Tick", Interval = TimeSpan.FromSeconds(1) });
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"running={timer.IsRunning}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        timer.Start();
        await h.Settle();
        timer.Stop();
        await h.Settle();

        Assert.Equal(["running=False", "running=True", "running=False"], h.Log.Where(entry => entry.StartsWith("running", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task RunningTimerKeepsTheInstanceAliveUntilStopped()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Tick", Interval = TimeSpan.FromSeconds(1) });

        timer.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(2));
        Assert.False(h.Scheduler.IsIdle);
        Assert.Equal(1, h.Scheduler.ActivityCount);

        timer.Stop();
        await h.Scheduler.WhenIdle().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(h.Scheduler.IsIdle);
        Assert.Equal(0, h.Scheduler.ActivityCount);
    }

    [Fact]
    public async Task ErrorInATickIsReportedAndTheNextTickProceeds()
    {
        await using SchedulerHarness h = new();
        int count = 0;
        TimerController timer = Timer(
            h,
            new TimerOptions { Name = "Flaky", Interval = TimeSpan.FromSeconds(1) },
            _ => ++count == 1 ? throw ScriptException.UserError("first tick fails") : ValueTask.CompletedTask);

        timer.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(3, count);
        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("timer Flaky tick", failure.Name);
    }

    [Fact]
    public async Task StartAndStopAreIdempotent()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Tick", Interval = TimeSpan.FromSeconds(1) });

        timer.Start();
        timer.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(1));
        timer.Stop();
        timer.Stop();
        await h.Settle();

        Assert.Equal(["tick 1"], h.Log);
        Assert.Equal(0, h.Scheduler.ActivityCount);
    }

    [Fact]
    public async Task RestartingAfterAStopBeginsANewInterval()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Tick", Interval = TimeSpan.FromSeconds(10) });

        timer.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(6));
        timer.Stop();
        await h.Settle();
        timer.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(9));
        Assert.Empty(h.Log);
        await h.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(["tick 16"], h.Log);
    }

    [Fact]
    public async Task DisposeStopsTheTimer()
    {
        await using SchedulerHarness h = new();
        TimerController timer = Timer(h, new TimerOptions { Name = "Tick", Interval = TimeSpan.FromSeconds(1) });
        timer.Start();
        await h.Settle();

        timer.Dispose();
        await h.Settle();
        timer.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(3));

        Assert.Empty(h.Log);
        Assert.Equal(0, h.Scheduler.ActivityCount);
    }

    [Fact]
    public async Task NonPositiveIntervalIsRejected()
    {
        await using SchedulerHarness h = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => Timer(h, new TimerOptions { Name = "Bad", Interval = TimeSpan.Zero }));
    }

    [Fact]
    public async Task FactoryCreatesATimerThatIsNotRunningYet()
    {
        await using SchedulerHarness h = new();
        ITimerController.IFactory factory = new ITimerController.Factory(h.Scheduler, h.Clock, h.Graph);

        ITimerController timer = factory.Create(new TimerOptions { Name = "Tick", Interval = TimeSpan.FromSeconds(1) }, _ => ValueTask.CompletedTask);

        Assert.Equal("Tick", timer.Name);
        Assert.False(await h.Run(() => timer.IsRunning));
    }
}
