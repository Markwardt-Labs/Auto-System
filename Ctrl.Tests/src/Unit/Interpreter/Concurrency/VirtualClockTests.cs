namespace Markwardt.ControlScript.Tests;

public sealed class VirtualClockTests
{
    [Fact]
    public async Task AdvanceResumesSleepersInDueOrderThenArrivalOrder()
    {
        await using SchedulerHarness h = new();
        h.Spawn(async token =>
        {
            await h.Sleep(30, token);
            h.Note("30 first");
        });
        h.Spawn(async token =>
        {
            await h.Sleep(10, token);
            h.Note("10");
        });
        h.Spawn(async token =>
        {
            await h.Sleep(30, token);
            h.Note("30 second");
        });
        await h.Settle();
        Assert.Equal(3, h.Clock.WaiterCount);

        await h.Advance(TimeSpan.FromMilliseconds(30));

        Assert.Equal(["10", "30 first", "30 second"], h.Log);
        Assert.Equal(0, h.Clock.WaiterCount);
    }

    [Fact]
    public async Task AdvanceMovesNowAndMonotonic()
    {
        await using SchedulerHarness h = new();
        DateTimeOffset before = h.Clock.Now;

        await h.Advance(TimeSpan.FromMinutes(90));

        Assert.Equal(TimeSpan.FromMinutes(90), h.Clock.Monotonic);
        Assert.Equal(before + TimeSpan.FromMinutes(90), h.Clock.Now);
    }

    [Fact]
    public async Task SleeperThatReArmsItselfFiresOncePerPeriodInOneAdvance()
    {
        await using SchedulerHarness h = new();
        List<TimeSpan> seen = [];
        TaskHandle ticker = h.Spawn(async token =>
        {
            for (int index = 0; index < 5; index++)
            {
                await h.Clock.Sleep(TimeSpan.FromSeconds(1), token);
                lock (seen)
                {
                    seen.Add(h.Clock.Monotonic);
                }
            }
        });
        await h.Settle();

        await h.Advance(TimeSpan.FromSeconds(5));
        await h.Await(ticker);

        Assert.Equal(Enumerable.Range(1, 5).Select(second => TimeSpan.FromSeconds(second)), seen);
    }

    [Fact]
    public async Task CancellingASleepRemovesTheWaiterAndThrows()
    {
        await using SchedulerHarness h = new();
        using CancellationTokenSource cancel = new();
        Task sleeping = h.Clock.Sleep(TimeSpan.FromSeconds(5), cancel.Token).AsTask();
        Assert.Equal(1, h.Clock.WaiterCount);

        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sleeping);
        Assert.Equal(0, h.Clock.WaiterCount);
    }

    [Fact]
    public async Task SleepWithAnAlreadyCancelledTokenThrowsAtOnce()
    {
        VirtualClock clock = new();
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await clock.Sleep(TimeSpan.FromSeconds(1), cancel.Token));
    }

    [Fact]
    public async Task ZeroSleepCompletesWithoutAdvancing()
    {
        VirtualClock clock = new();

        await clock.Sleep(TimeSpan.Zero).AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, clock.WaiterCount);
    }

    [Fact]
    public async Task AdvanceWithoutASettlementStillResumesWaiters()
    {
        VirtualClock clock = new();
        Task sleeping = clock.Sleep(TimeSpan.FromSeconds(2)).AsTask();

        await clock.Advance(TimeSpan.FromSeconds(2));

        await sleeping.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(2), clock.Monotonic);
    }

    [Fact]
    public async Task AdvanceUsesTheAttachedSettlementBetweenWaiters()
    {
        VirtualClock clock = new();
        Mock<ISettlement> settlement = new();
        settlement.Setup(item => item.Settle(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        clock.Settlement = settlement.Object;
        Task first = clock.Sleep(TimeSpan.FromSeconds(1)).AsTask();
        Task second = clock.Sleep(TimeSpan.FromSeconds(2)).AsTask();

        await clock.Advance(TimeSpan.FromSeconds(2));

        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        settlement.Verify(item => item.Settle(It.IsAny<CancellationToken>()), Times.AtLeast(2));
    }

    [Fact]
    public async Task ScriptTaskCanAdvanceTheClockItselfLikeAutomationAdvanceTime()
    {
        await using SchedulerHarness h = new();
        TaskHandle sleeper = h.Spawn(async token =>
        {
            await h.Sleep(500, token);
            h.Note("sleeper woke");
        });
        TaskHandle driver = h.Spawn(async token =>
        {
            await h.Clock.Advance(TimeSpan.FromMilliseconds(500), token);
            h.Note("driver continues");
        });

        await h.Await(driver);
        await h.Await(sleeper);

        Assert.Equal(["sleeper woke", "driver continues"], h.Log);
    }
}
