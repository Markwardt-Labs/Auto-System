namespace Markwardt.ControlScript.Tests;

public sealed class ServiceRunnerTests
{
    private ServiceRunner Service(SchedulerHarness h, ServiceOptions options, Func<CancellationToken, ValueTask> body)
        => new(h.Scheduler, h.Clock, h.Graph, options, body);

    [Fact]
    public async Task ServiceRunsUntilStoppedAndStopCancelsIt()
    {
        await using SchedulerHarness h = new();
        ServiceRunner service = Service(h, new ServiceOptions { Name = "Watcher" }, async token =>
        {
            try
            {
                h.Note("started");
                await h.Sleep(1_000_000, token);
            }
            finally
            {
                h.Note("cleaned up");
            }
        });

        service.Start();
        await h.Settle();
        Assert.True(await h.Run(() => service.IsRunning));
        Assert.False(h.Scheduler.IsIdle);

        await service.Stop().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(["started", "cleaned up"], h.Log);
        Assert.False(await h.Run(() => service.IsRunning));
        await h.Scheduler.WhenIdle().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(h.Failures);
    }

    [Fact]
    public async Task ServiceWithRestartRunsAgainAfterTheDelayWhenItFails()
    {
        await using SchedulerHarness h = new();
        int attempts = 0;
        ServiceRunner service = Service(h, new ServiceOptions { Name = "Flaky", Restarts = true, RestartDelay = TimeSpan.FromSeconds(2) }, async token =>
        {
            int attempt = Interlocked.Increment(ref attempts);
            h.Note($"attempt {attempt} at {h.Clock.Monotonic.TotalSeconds}");
            if (attempt < 3)
            {
                throw ScriptException.NetworkError("lost connection");
            }

            await h.Sleep(1_000_000, token);
        });

        service.Start();
        await h.Settle();
        Assert.Equal(["attempt 1 at 0"], h.Log);

        await h.Advance(TimeSpan.FromSeconds(1));
        Assert.Single(h.Log);
        await h.Advance(TimeSpan.FromSeconds(1));
        await h.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(["attempt 1 at 0", "attempt 2 at 2", "attempt 3 at 4"], h.Log);
        Assert.Equal(2, service.Restarts);
        Assert.Equal(2, h.Failures.Count);
        Assert.All(h.Failures, failure => Assert.Equal("service Flaky", failure.Name));
        Assert.True(await h.Run(() => service.IsRunning));
        await service.Stop();
    }

    [Fact]
    public async Task ServiceWithoutRestartLogsTheErrorAndStaysStopped()
    {
        await using SchedulerHarness h = new();
        ServiceRunner service = Service(h, new ServiceOptions { Name = "Once" }, _ => throw ScriptException.UserError("crashed"));

        service.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(30));

        Assert.False(await h.Run(() => service.IsRunning));
        Assert.Equal(0, service.Restarts);
        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("service Once", failure.Name);
        Assert.True(h.Scheduler.IsIdle);
    }

    [Fact]
    public async Task ServiceThatEndsNormallyIsNotRestarted()
    {
        await using SchedulerHarness h = new();
        int runs = 0;
        ServiceRunner service = Service(h, new ServiceOptions { Name = "Short", Restarts = true }, _ =>
        {
            Interlocked.Increment(ref runs);
            return ValueTask.CompletedTask;
        });

        service.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(1, runs);
        Assert.False(await h.Run(() => service.IsRunning));
        Assert.Empty(h.Failures);
    }

    [Fact]
    public async Task DefaultRestartDelayIsOneSecond()
    {
        await using SchedulerHarness h = new();
        int attempts = 0;
        ServiceRunner service = Service(h, new ServiceOptions { Name = "Default", Restarts = true }, async token =>
        {
            if (Interlocked.Increment(ref attempts) == 1)
            {
                throw ScriptException.UserError("once");
            }

            await h.Sleep(1_000_000, token);
        });

        service.Start();
        await h.Settle();
        await h.Advance(TimeSpan.FromMilliseconds(999));
        Assert.Equal(1, attempts);
        await h.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(2, attempts);
        await service.Stop();
    }

    [Fact]
    public async Task StopDuringTheRestartDelayCancelsTheRestart()
    {
        await using SchedulerHarness h = new();
        int attempts = 0;
        ServiceRunner service = Service(h, new ServiceOptions { Name = "Waiting", Restarts = true, RestartDelay = TimeSpan.FromSeconds(10) }, _ =>
        {
            Interlocked.Increment(ref attempts);
            throw ScriptException.UserError("fails");
        });
        service.Start();
        await h.Settle();

        await service.Stop().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        await h.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(1, attempts);
        Assert.False(await h.Run(() => service.IsRunning));
    }

    [Fact]
    public async Task ShutdownOfTheSchedulerCancelsRunningServices()
    {
        await using SchedulerHarness h = new();
        ServiceRunner service = Service(h, new ServiceOptions { Name = "Long" }, async token =>
        {
            try
            {
                await h.Sleep(1_000_000, token);
            }
            finally
            {
                h.Note("service finally");
            }
        });
        service.Start();
        await h.Settle();

        await h.Scheduler.Shutdown();

        Assert.Equal(["service finally"], h.Log);
        Assert.Equal(0, h.Scheduler.LiveTaskCount);
    }

    [Fact]
    public async Task FactoryCreatesAServiceThatIsNotRunningYet()
    {
        await using SchedulerHarness h = new();
        IServiceRunner.IFactory factory = new IServiceRunner.Factory(h.Scheduler, h.Clock, h.Graph);

        IServiceRunner service = factory.Create(new ServiceOptions { Name = "Watcher" }, _ => ValueTask.CompletedTask);

        Assert.Equal("Watcher", service.Name);
        Assert.False(await h.Run(() => service.IsRunning));
    }
}
