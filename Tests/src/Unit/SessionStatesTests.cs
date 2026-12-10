namespace Markwardt.AutoSystem.Tests;

public sealed class SessionStatesTests
{
    private static AutoSystemPaths Paths(TempFolder folder)
        => new() { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") };

    [Fact]
    public async Task CompletedSessionsAreRememberedAndCanBeReopened()
    {
        using TempFolder folder = new();
        SessionStates states = new(Paths(folder), TimeProvider.System);
        List<string> changed = [];
        states.Changed += changed.Add;

        await states.Complete("a");
        Assert.Contains("a", (await states.Completed()).Keys);
        await states.Reopen("a");
        Assert.Empty(await states.Completed());
        Assert.Equal(["a", "a"], changed);
    }

    [Fact]
    public async Task SessionsCompletedLongerThanTheAgeAgoAreExpired()
    {
        using TempFolder folder = new();
        FixedClock clock = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        SessionStates states = new(Paths(folder), clock);
        await states.Complete("old");
        clock.Now = clock.Now.AddDays(1.5);
        await states.Complete("new");
        clock.Now = clock.Now.AddDays(1);

        Assert.Equal(["old"], await states.Expired(TimeSpan.FromDays(2)));
        await states.Forget("old");
        Assert.Empty(await states.Expired(TimeSpan.FromDays(2)));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow()
            => Now;
    }

    [Fact]
    public async Task EscalatedSessionsAndThePreparedOneAreRemembered()
    {
        using TempFolder folder = new();
        SessionStates states = new(Paths(folder), TimeProvider.System);

        await states.Escalate("a");
        await states.SetSpare("b");
        SessionStates again = new(Paths(folder), TimeProvider.System);

        Assert.True(await again.IsEscalated("a"));
        Assert.False(await again.IsEscalated("b"));
        Assert.Equal("b", await again.Spare());
        await again.Forget("a");
        await again.SetSpare(null);
        Assert.False(await again.IsEscalated("a"));
        Assert.Null(await again.Spare());
    }
}
