namespace Markwardt.AutoSystem.Tests;

public sealed class StandingTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly ManualClock clock = new() { Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero) };
    private readonly Mock<IAgentService> service = new();
    private readonly Mock<ISystemWatch> watch = new();
    private readonly StandingRequests requests;

    public StandingTests()
    {
        requests = new(new() { DataDirectory = folder.Path, SetupDirectory = folder.Path, CompositorSocket = folder.File("none"), RuntimeDirectory = folder.Path }, clock);
        service.Setup(item => item.Create(null, It.IsAny<CancellationToken>())).ReturnsAsync("s1");
    }

    public void Dispose()
        => folder.Dispose();

    private StandingRunner Runner()
        => new(requests, service.Object, watch.Object, clock);

    private int Sent()
        => service.Invocations.Count(call => call.Method.Name == nameof(IAgentService.Send));

    [Theory]
    [InlineData("every 30m", TriggerKind.Every)]
    [InlineData("every 2h", TriggerKind.Every)]
    [InlineData("daily 7:30", TriggerKind.Daily)]
    [InlineData("weekly sunday 03:00", TriggerKind.Weekly)]
    [InlineData("in 20m", TriggerKind.Once)]
    [InlineData("at 2026-12-31 15:30", TriggerKind.Once)]
    [InlineData("boot", TriggerKind.Boot)]
    [InlineData("service-failed", TriggerKind.ServiceFailed)]
    [InlineData("disk-low 10%", TriggerKind.DiskLow)]
    [InlineData("drive-added My Backup", TriggerKind.DriveAdded)]
    [InlineData("file-changes /home/apps/My Files", TriggerKind.FileChanges)]
    public void TriggersAreRead(string text, TriggerKind kind)
        => Assert.Equal(kind, Trigger.Parse(text).Kind);

    [Theory]
    [InlineData("")]
    [InlineData("sometimes")]
    [InlineData("every 0m")]
    [InlineData("every 3y")]
    [InlineData("in 0m")]
    [InlineData("at tomorrow")]
    [InlineData("at 2026-13-01 10:00")]
    [InlineData("daily 25:00")]
    [InlineData("weekly su 03:00")]
    [InlineData("disk-low 0")]
    [InlineData("file-changes relative")]
    public void WrongTriggersAreRefusedWithTheForms(string text)
        => Assert.Contains(Trigger.Forms, Assert.Throws<ArgumentException>(() => Trigger.Parse(text)).Message);

    [Fact]
    public void ADriveNameAndAPathKeepTheirSpaces()
    {
        Assert.Equal("My Backup", Trigger.Parse("drive-added My Backup").Argument);
        Assert.Equal("/home/apps/My Files", Trigger.Parse("file-changes /home/apps/My Files").Argument);
    }

    [Fact]
    public async Task RequestsAreKeptAndCanBeSwitchedOffAndRemoved()
    {
        StandingRequest first = await requests.Add(" back up ", "daily 03:00");
        StandingRequest second = await requests.Add("update", "boot");
        Assert.Equal((1, 2, "back up"), (first.Id, second.Id, first.Request));
        Assert.True(await requests.Change(first.Id, request => request with { Enabled = false }));
        Assert.True(await requests.Remove(second.Id));
        Assert.False(await requests.Remove(second.Id));
        Assert.False(await requests.Change(9, request => request));
        Assert.False(Assert.Single(await requests.List()).Enabled);
        await Assert.ThrowsAsync<ArgumentException>(() => requests.Add(" ", "boot"));
        await Assert.ThrowsAsync<ArgumentException>(() => requests.Add("x", "never"));
    }

    [Fact]
    public async Task ATimedRequestRunsInASessionOfItsOwnWhenItIsDue()
    {
        await requests.Add("check the disk", "every 1h");
        await Runner().Tick();
        Assert.Equal(0, Sent());

        clock.Now += TimeSpan.FromHours(1);
        await Runner().Tick();
        await Runner().Tick();

        Assert.Equal(1, Sent());
        service.Verify(item => item.Rename("s1", "Standing: check the disk", It.IsAny<CancellationToken>()));
        service.Verify(item => item.Send("s1", "check the disk", It.Is<string>(note => note.Contains("standing request number 1")), null, It.IsAny<CancellationToken>()));
        Assert.Equal("s1", Assert.Single(await requests.List()).LastSession);
    }

    [Fact]
    public async Task ARunThatIsStillWorkingIsNotStartedAgainAndAFailedOneIsNotRepeatedAtOnce()
    {
        await requests.Add("a", "every 1m");
        clock.Now += TimeSpan.FromMinutes(2);
        service.Setup(item => item.Send("s1", "a", It.IsAny<string>(), null, It.IsAny<CancellationToken>())).ThrowsAsync(new AgentServiceException("no agent"));
        await Runner().Tick();
        await Runner().Tick();
        Assert.Equal(1, Sent());

        service.Setup(item => item.IsWorking("s1")).Returns(true);
        clock.Now += TimeSpan.FromMinutes(2);
        await Runner().Tick();
        Assert.Equal(1, Sent());
    }

    [Theory]
    [InlineData("in 30m", 30)]
    [InlineData("at 2026-06-01 12:30", 30)]
    public async Task AReminderRunsOnceWhenItIsDueAndIsThenGone(string trigger, int minutes)
    {
        ManualClock utc = new UtcClock() { Now = clock.Now };
        StandingRunner runner = new(requests, service.Object, watch.Object, utc);
        await requests.Add("remind me about the oven", trigger);
        utc.Now += TimeSpan.FromMinutes(minutes - 1);
        await runner.Tick();
        Assert.Equal(0, Sent());

        utc.Now += TimeSpan.FromMinutes(2);
        await runner.Tick();
        await runner.Tick();

        Assert.Equal(1, Sent());
        Assert.Empty(await requests.List());
    }

    [Fact]
    public async Task AReminderThatCouldNotStartIsKeptSwitchedOffAndNotRepeated()
    {
        await requests.Add("remind me", "in 1m");
        clock.Now += TimeSpan.FromMinutes(2);
        service.Setup(item => item.Send("s1", "remind me", It.IsAny<string>(), null, It.IsAny<CancellationToken>())).ThrowsAsync(new AgentServiceException("no agent"));

        await Runner().Tick();
        await Runner().Tick();

        Assert.Equal(1, Sent());
        Assert.False(Assert.Single(await requests.List()).Enabled);
    }

    [Theory]
    [InlineData("daily 13:00", 1, 0)]
    [InlineData("daily 11:00", 23, 0)]
    [InlineData("weekly tue 12:00", 24, 0)]
    public async Task ADayOrWeekWaitsForItsNextTime(string trigger, int hours, int minutes)
    {
        ManualClock utc = new UtcClock() { Now = clock.Now };
        StandingRunner runner = new(requests, service.Object, watch.Object, utc);
        await requests.Add("a", trigger);
        utc.Now += new TimeSpan(hours, minutes, 0) - TimeSpan.FromMinutes(1);
        await runner.Tick();
        Assert.Equal(0, Sent());
        utc.Now += TimeSpan.FromMinutes(2);
        await runner.Tick();
        Assert.Equal(1, Sent());
    }

    [Fact]
    public async Task EventsRunARequestOnceForEachChange()
    {
        watch.SetupGet(item => item.BootId).Returns("first");
        watch.Setup(item => item.FailedUnits(It.IsAny<CancellationToken>())).ReturnsAsync(["old.service"]);
        watch.Setup(item => item.FreePercent()).Returns(50);
        watch.Setup(item => item.Drives()).Returns(["system"]);
        await requests.Add("boot", "boot");
        await requests.Add("service", "service-failed");
        await requests.Add("disk", "disk-low 10");
        await requests.Add("drive", "drive-added BACKUP");
        StandingRunner runner = Runner();
        await runner.Tick();
        Assert.Equal(0, Sent());

        watch.SetupGet(item => item.BootId).Returns("second");
        watch.Setup(item => item.FailedUnits(It.IsAny<CancellationToken>())).ReturnsAsync(["old.service", "new.service"]);
        watch.Setup(item => item.FreePercent()).Returns(5);
        watch.Setup(item => item.Drives()).Returns(["system", "OTHER", "BACKUP"]);
        await runner.Tick();
        await runner.Tick();

        Assert.Equal(4, Sent());
        service.Verify(item => item.Send("s1", "service", It.Is<string>(note => note.Contains("new.service") && !note.Contains("old.service")), null, It.IsAny<CancellationToken>()));
        service.Verify(item => item.Send("s1", "drive", It.Is<string>(note => note.Contains("BACKUP") && !note.Contains("OTHER")), null, It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task AChangedFileIsWaitedForUntilItStaysTheSame()
    {
        watch.Setup(item => item.Stamp("/tmp/x")).Returns("1");
        await requests.Add("read it", "file-changes /tmp/x");
        StandingRunner runner = Runner();
        await runner.Tick();
        watch.Setup(item => item.Stamp("/tmp/x")).Returns("2");
        await runner.Tick();
        watch.Setup(item => item.Stamp("/tmp/x")).Returns("3");
        await runner.Tick();
        Assert.Equal(0, Sent());
        await runner.Tick();
        await runner.Tick();
        Assert.Equal(1, Sent());
    }

    [Fact]
    public async Task TheAgentArrangesStandingRequestsWithItsTool()
    {
        PromptTool tool = Assert.Single(new StandingTools(requests).Create("s1"));
        Assert.Equal("standing_requests", tool.Name);
    }

    [Fact]
    public async Task TheSystemIsWatched()
    {
        Mock<IProcessRunner> runner = new();
        runner.Setup(item => item.Run("systemctl", It.IsAny<IReadOnlyList<string>>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "a.service loaded failed failed A\nb.service loaded failed failed B\n", string.Empty));
        SystemWatch system = new(runner.Object);
        Assert.Equal(["a.service", "b.service"], await system.FailedUnits());
        Assert.InRange(system.FreePercent(), 0, 100);
        Assert.NotEmpty(system.BootId);
        Assert.NotNull(system.Drives());

        Assert.Equal("missing", system.Stamp(folder.File("none")));
        string empty = system.Stamp(folder.Path);
        await File.WriteAllTextAsync(folder.File("file"), "x");
        Assert.NotEqual(empty, system.Stamp(folder.Path));
        Assert.EndsWith(":1", system.Stamp(folder.File("file")));
    }

    private sealed class UtcClock : ManualClock
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public async Task ARunThatFailsOnTheDiskIsNotRepeatedAtOnce()
    {
        await requests.Add("a", "every 1m");
        clock.Now += TimeSpan.FromMinutes(2);
        service.Setup(item => item.Send("s1", "a", It.IsAny<string>(), null, It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("disk full"));

        await Runner().Tick();
        await Runner().Tick();

        Assert.Equal(1, Sent());
    }

    [Fact]
    public async Task NothingIsStartedWhenTheRunCannotBeRecorded()
    {
        Mock<IStandingRequests> broken = new();
        broken.Setup(item => item.List(It.IsAny<CancellationToken>())).ReturnsAsync([new StandingRequest { Id = 1, Request = "a", Trigger = "every 1m", Added = clock.Now - TimeSpan.FromHours(1) }]);
        broken.Setup(item => item.Change(1, It.IsAny<Func<StandingRequest, StandingRequest>>(), It.IsAny<CancellationToken>())).ThrowsAsync(new UnauthorizedAccessException("read only"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new StandingRunner(broken.Object, service.Object, watch.Object, clock).Tick());

        service.Verify(item => item.Create(It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void DrivesAreNamedAsTheirLabelsAre()
    {
        Directory.CreateDirectory(folder.File("disk/by-label"));
        File.WriteAllText(folder.File(@"disk/by-label/My\x20Backup"), string.Empty);

        Assert.Equal(["My Backup"], new SystemWatch(Mock.Of<IProcessRunner>(), folder.File("disk")).Drives());
    }

    [Fact]
    public void ARenameInAWatchedFolderChangesItsStamp()
    {
        SystemWatch system = new(Mock.Of<IProcessRunner>());
        Directory.CreateDirectory(folder.File("watched"));
        File.WriteAllText(folder.File("watched/before"), "x");
        string stamp = system.Stamp(folder.File("watched"));

        File.Move(folder.File("watched/before"), folder.File("watched/after"));

        Assert.NotEqual(stamp, system.Stamp(folder.File("watched")));
    }
}
