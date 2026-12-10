namespace Markwardt.AutoSystem.Tests;

public sealed class RescueHistoryTests : IDisposable
{
    public RescueHistoryTests()
    {
        paths = new RescuePaths { Data = folder.File("data"), Scripts = folder.File("System"), Factory = folder.File("factory") };
        Directory.CreateDirectory(paths.Scripts);
    }

    private readonly TempFolder folder = new();
    private readonly RescuePaths paths;
    private readonly ManualClock clock = new();

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task SavesOnlyTheScriptsThatChanged()
    {
        Write("Shell.ctrl", "one");
        Write("Commands/auto-a.ctrl", "a");
        ScriptHistory history = History();

        Assert.Equal(2, (await history.Record()).Count);
        Assert.Empty(await history.Record());

        clock.Now += TimeSpan.FromMinutes(1);
        Write("Shell.ctrl", "two");

        ScriptVersion added = Assert.Single(await history.Record());
        Assert.Equal("Shell.ctrl", added.Script);
        Assert.Equal(["two", "one"], history.Versions("Shell.ctrl").Select(version => File.ReadAllText(version.File)));
        Assert.Single(history.Versions("Commands/auto-a.ctrl"));
        Assert.Equal("Shell.ctrl", history.Recent(1).Single().Script);
    }

    [Fact]
    public async Task LeavesOutHiddenLinkedLargeAndOtherFiles()
    {
        Write("notes.txt", "text");
        Write(".hidden.ctrl", "x");
        Write("Big.ctrl", new string('x', 100));
        Write("Small.ctrl", "x");
        File.CreateSymbolicLink(Path.Combine(paths.Scripts, "Link.ctrl"), Path.Combine(paths.Scripts, "Small.ctrl"));

        IReadOnlyList<ScriptVersion> added = await History(new HistoryLimits { FileBytes = 50 }).Record();

        Assert.Equal("Small.ctrl", Assert.Single(added).Script);
    }

    [Fact]
    public async Task MarksDeletedScriptsAndForgetsThemLater()
    {
        Write("Mine.ctrl", "mine");
        ScriptHistory history = History();
        await history.Record();
        File.Delete(Path.Combine(paths.Scripts, "Mine.ctrl"));

        Assert.True(Assert.Single(await history.Record()).Deleted);
        Assert.Empty(await history.Record());
        Assert.Equal(2, history.Versions("Mine.ctrl").Count);

        clock.Now += TimeSpan.FromDays(91);
        await history.Record();

        Assert.Empty(history.Versions("Mine.ctrl"));
    }

    [Fact]
    public async Task KeepsTheOrderWhenTheClockGoesBack()
    {
        ScriptHistory history = History();
        Write("A.ctrl", "first");
        await history.Record();
        clock.Now -= TimeSpan.FromDays(400);
        Write("A.ctrl", "second");
        await history.Record();

        Assert.Equal(["second", "first"], history.Versions("A.ctrl").Select(version => File.ReadAllText(version.File)));
    }

    [Fact]
    public async Task KeepsTheNewestAndTheLastOfEachDay()
    {
        ScriptHistory history = History(new HistoryLimits { Newest = 2, Daily = TimeSpan.FromDays(30) });
        DateTimeOffset start = clock.Now;
        foreach ((int day, int hour) in ((int, int)[])[(0, 1), (0, 2), (1, 1), (1, 2), (2, 1), (2, 2), (2, 3)])
        {
            clock.Now = start + TimeSpan.FromDays(day) + TimeSpan.FromHours(hour);
            Write("A.ctrl", $"{day}-{hour}");
            await history.Record();
        }

        Assert.Equal(["2-3", "2-2", "1-2", "0-2"], history.Versions("A.ctrl").Select(version => File.ReadAllText(version.File)));

        clock.Now = start + TimeSpan.FromDays(100);
        await history.Record();

        Assert.Equal(["2-3", "2-2"], history.Versions("A.ctrl").Select(version => File.ReadAllText(version.File)));
    }

    [Fact]
    public async Task DropsTheOldestWhenFullButNeverTheNewestOfAScript()
    {
        ScriptHistory history = History(new HistoryLimits { Bytes = 25 });
        Write("Old.ctrl", new string('o', 10));
        await history.Record();
        clock.Now += TimeSpan.FromMinutes(1);
        for (int i = 0; i < 3; i++)
        {
            Write("A.ctrl", new string((char)('a' + i), 10));
            await history.Record();
            clock.Now += TimeSpan.FromMinutes(1);
        }

        Assert.Single(history.Versions("Old.ctrl"));
        Assert.Equal(new string('c', 10), File.ReadAllText(Assert.Single(history.Versions("A.ctrl")).File));
    }

    [Fact]
    public async Task WatcherSavesAfterAChange()
    {
        Write("A.ctrl", "one");
        ScriptHistory history = History();
        using CancellationTokenSource stop = new();
        Task run = new HistoryWatcher(paths, history, _ => { }, TimeSpan.FromMilliseconds(50), TimeSpan.FromSeconds(30)).Run(stop.Token);
        await Until(() => history.Versions("A.ctrl").Count == 1);

        clock.Now += TimeSpan.FromMinutes(1);
        Write("A.ctrl", "two");
        await Until(() => history.Versions("A.ctrl").Count == 2);

        await stop.CancelAsync();
        await run;
    }

    [Fact]
    public async Task WatcherLogsFailuresAndGoesOn()
    {
        Mock<IScriptHistory> history = new();
        history.Setup(h => h.Record(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("disk full"));
        List<string> log = [];
        Directory.Delete(paths.Scripts);
        using CancellationTokenSource stop = new();
        Task run = new HistoryWatcher(paths, history.Object, log.Add, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10)).Run(stop.Token);
        await Until(() => log.Count >= 2);

        await stop.CancelAsync();
        await run;
        Assert.Contains("disk full", log[0]);
    }

    private async Task Until(Func<bool> done)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Timed out.");
            await Task.Delay(10);
        }
    }

    private ScriptHistory History(HistoryLimits? limits = null)
        => new(paths, limits ?? new HistoryLimits(), new ScriptTree(), clock);

    private void Write(string script, string content)
    {
        string file = Path.Combine(paths.Scripts, script);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
