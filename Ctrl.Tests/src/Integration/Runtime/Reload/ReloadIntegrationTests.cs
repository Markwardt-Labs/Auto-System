namespace Markwardt.ControlScript.Tests;

public sealed class ReloadIntegrationTests
{
    private readonly string counter = "state count = 0\n\nfunction Bump()\n  count += 1\n\nwindow MainWindow\n  Title: \"Counter\"\n\n  Column\n    Text \"Count: {count}\"\n\n    Button \"+\" => Bump()\n      Name: PlusButton\n";

    private async Task Click(IInstance instance, string target)
        => await instance.Ui!.Input(instance.UiRuntime!.Windows.Registry.Windows[0], new UiInputAction { Kind = UiInputKind.Click, Target = target });

    [Fact]
    public async Task AHotReloadKeepsStateAndRebuildsTheWindow()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Counter.ctrl", counter);
        IInstance instance = await fixture.Start(file);
        await Click(instance, "PlusButton");
        await Click(instance, "PlusButton");
        File.WriteAllText(file, counter.Replace("Count: {count}", "Total: {count}", StringComparison.Ordinal).Replace("count += 1", "count += 10", StringComparison.Ordinal));
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        Assert.Contains("count", report.StatesKept);
        Assert.Empty(report.StatesReset);
        Assert.Contains("MainWindow", report.WindowsRebuilt);
        Assert.Equal(["Bump"], report.FunctionsChanged);
        Assert.Contains("Total: 2", await instance.Ui!.Outline(instance.UiRuntime!.Windows.Registry.Windows[0]));
        await Click(instance, "PlusButton");
        Assert.Equal("12", (await instance.Evaluate("count")).Describe());
        Assert.Equal(1, instance.WindowCount);
        await instance.Stop();
    }

    [Fact]
    public async Task ARejectedReloadKeepsTheRunningVersionAndReportsDiagnostics()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Counter.ctrl", counter);
        IInstance instance = await fixture.Start(file);
        await Click(instance, "PlusButton");
        File.WriteAllText(file, counter.Replace("Column", "Colum", StringComparison.Ordinal));
        ReloadReport report = await instance.Reload();
        Assert.False(report.Applied);
        Assert.NotEmpty(report.Diagnostics);
        Assert.NotNull(report.RejectedReason);
        Assert.Contains("Count: 1", await instance.Ui!.Outline(instance.UiRuntime!.Windows.Registry.Windows[0]));
        await Click(instance, "PlusButton");
        Assert.Equal("2", (await instance.Evaluate("count")).Describe());
        await instance.Stop();
    }

    [Theory]
    [InlineData("window MainWindow\n  Title: \"Counter\"\n  let items = [1]\n  state bad = items[5]\n  Text \"{bad}\"\n\ntimer Tick every 20Milliseconds => ticks += 100000\n")]
    [InlineData("window MainWindow\n  Text \"ok\"\n\nwindow Second\n  Text \"two\"\n\ntimer Tick every 20Milliseconds => ticks += 100000\ntimer Broken every 1Millisecond => ticks += 1\n")]
    public async Task AReloadThatFailsWhileBeingBuiltChangesNothing(string broken)
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Half.ctrl", "state ticks = 0\n\nwindow MainWindow\n  Title: \"Counter\"\n  Button \"+\" => ticks += 1000\n    Name: PlusButton\n\ntimer Tick every 20Milliseconds => ticks += 1\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "state ticks = 0\n\n" + broken);

        ReloadReport report = await instance.Reload();

        Assert.False(report.Applied);
        int before = int.Parse((await instance.Evaluate("ticks")).Describe(), CultureInfo.InvariantCulture);
        await fixture.WaitFor(() => int.Parse(instance.Evaluate("ticks").AsTask().Result.Describe(), CultureInfo.InvariantCulture) > before);
        await Click(instance, "PlusButton");
        int after = int.Parse((await instance.Evaluate("ticks")).Describe(), CultureInfo.InvariantCulture);
        Assert.InRange(after, 1000, 99999);
        Assert.Equal(1, instance.WindowCount);
        Assert.Equal("MainWindow", Assert.Single(instance.UiRuntime!.Windows.Registry.Windows).Definition.Name);
        await instance.Stop();
    }

    [Fact]
    public async Task AFileImportedOnlyByARejectedVersionIsWatched()
    {
        await using RuntimeFixture fixture = new();
        fixture.Options = fixture.Options with { WatchFiles = true };
        string file = fixture.Write("Grow.ctrl", "function Get() => 1\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        fixture.Write("Extra.ctrl", "function Value( => 2\n");
        File.WriteAllText(file, "import \"Extra.ctrl\"\n\nfunction Get() => Value()\n\napplication\n  KeepAlive: true\n");
        await fixture.WaitFor(() => instance.LastReload is { Applied: false }, 10);

        File.WriteAllText(Path.Combine(fixture.Work, "Extra.ctrl"), "function Value() => 2\n");

        await fixture.WaitFor(() => instance.LastReload is { Applied: true }, 10);
        Assert.Equal("2", (await instance.Evaluate("Get()")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task ABrokenIndentationNeverReplacesAWorkingScript()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Counter.ctrl", counter);
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, counter + "   function Half(\n");
        ReloadReport report = await instance.Reload();
        Assert.False(report.Applied);
        Assert.Equal(InstanceStatus.Running, instance.Status);
        await instance.Stop();
    }

    [Fact]
    public async Task AFormerlyRenameKeepsTheValueAndADroppedStateWarns()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Rename.ctrl", "state items = 5\nstate gone = 7\nstate empty = 0\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "state entries = 0 formerly items\nstate fresh = 1\n\napplication\n  KeepAlive: true\n");
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        Assert.Contains("entries", report.StatesKept);
        Assert.Contains("fresh", report.StatesNew);
        Assert.Contains("gone", report.StatesDropped);
        Assert.Contains("empty", report.StatesDropped);
        Assert.Single(report.Warnings);
        Assert.Contains("gone", report.Warnings[0]);
        Assert.Equal("5", (await instance.Evaluate("entries")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task AChangedAnnotationConvertsOrResets()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Types.ctrl", "state amount = \"12\"\nstate label = 3\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "state amount: Integer = 0\nstate label: Duration = 1Second\n\napplication\n  KeepAlive: true\n");
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        Assert.Equal("12", (await instance.Evaluate("amount")).Describe());
        Assert.Contains("amount", report.StatesKept);
        await instance.Stop();
    }

    [Theory]
    [InlineData("state items = 5 persisted", "state entries = 0 persisted formerly items", "entries")]
    [InlineData("state items = \"5\" persisted", "state items: Integer = 0 persisted", "items")]
    public async Task APersistedStateThatAReloadRenamesOrConvertsIsStillSaved(string before, string after, string name)
    {
        await using RuntimeFixture fixture = new();
        string Script(string state) => $"{state}\n\nfunction Change()\n  {state.Split(' ', ':')[1]} = 9\n\napplication\n  KeepAlive: true\n";
        string file = fixture.Write("Saved.ctrl", Script(before).Replace("= 9", before.Contains('"') ? "= \"5\"" : "= 5", StringComparison.Ordinal));
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, Script(after));
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);

        await instance.Call("Change", []);
        await instance.Stop();
        IInstance again = await fixture.Start(file);

        Assert.Equal("9", (await again.Evaluate(name)).Describe());
        await again.Stop();
    }

    [Fact]
    public async Task OnReloadRunsAfterTheSwapAndRunningTasksKeepTheirCode()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Hooks.ctrl", "state reloads = 0\nstate label = \"old\"\n\non Reload\n  reloads += 1\n\nfunction Name() => \"old\"\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "state reloads = 0\nstate label = \"old\"\n\non Reload\n  reloads += 1\n\nfunction Name() => \"new\"\n\napplication\n  KeepAlive: true\n");
        await instance.Reload();
        Assert.Equal("1", (await instance.Evaluate("reloads")).Describe());
        Assert.Equal("\"new\"", (await instance.Evaluate("Name()")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task ReloadAddsTimersAtOnceAndStopsRemovedOnes()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Timers.ctrl", "state fast = 0\nstate slow = 0\n\ntimer Slow every 1Hour => slow += 1\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "state fast = 0\nstate slow = 0\n\ntimer Fast every 50Milliseconds => fast += 1\n\napplication\n  KeepAlive: true\n");
        ReloadReport report = await instance.Reload();
        Assert.Contains("Timer Fast", report.EntitiesAdded);
        Assert.Contains("Timer Slow", report.EntitiesRemoved);
        await fixture.WaitFor(() => instance.Evaluate("fast").AsTask().Result.Describe() != "0");
        await Assert.ThrowsAsync<ScriptException>(async () => await instance.Evaluate("Slow.IsRunning"));
        await instance.Stop();
    }

    [Fact]
    public async Task ARemovedWindowClosesAndANewOneOpens()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Windows.ctrl", "window First\n  Title: \"First\"\n  Text \"one\"\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "window Second\n  Title: \"Second\"\n  Text \"two\"\n");
        ReloadReport report = await instance.Reload();
        Assert.Contains("Window Second", report.EntitiesAdded);
        Assert.Contains("Window First", report.EntitiesRemoved);
        Assert.Equal(["Second"], instance.UiRuntime!.Windows.Registry.Windows.Select(window => window.Definition.Name));
        await instance.Stop();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AReloadThatAddsHostCallsAppliesAtOnce(bool headless)
    {
        await using RuntimeFixture fixture = new(headlessRuntime: headless, runtimeName: headless ? "agent" : "default");
        string file = fixture.Write("Widen.ctrl", "state x = 1\n\nfunction Greet() => \"none\"\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "state x = 2\n\nfunction Greet() => Process.Output([\"echo\", \"hello\"])\n\napplication\n  KeepAlive: true\n");

        ReloadReport report = await instance.Reload();

        Assert.True(report.Applied, report.RejectedReason);
        Assert.Equal("\"hello\"", (await instance.Evaluate("Greet()")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task EditingTheFileReloadsTheInstanceAfterTheDebounce()
    {
        await using RuntimeFixture fixture = new();
        fixture.Options = fixture.Options with { WatchFiles = true };
        string file = fixture.Write("Watch.ctrl", "state x = 1\n\nfunction Name() => \"old\"\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, "state x = 1\n\nfunction Name() => \"new\"\n\napplication\n  KeepAlive: true\n");
        await fixture.WaitFor(() => instance.LastReload is { Applied: true }, 10);
        Assert.Equal("\"new\"", (await instance.Evaluate("Name()")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task EditingAnImportedFileReloadsToo()
    {
        await using RuntimeFixture fixture = new();
        fixture.Options = fixture.Options with { WatchFiles = true };
        fixture.Write("Lib.ctrl", "function Value() => 1\n");
        string file = fixture.Write("Importer.ctrl", "import \"Lib.ctrl\"\n\nfunction Get() => Value()\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        Assert.Equal("1", (await instance.Evaluate("Get()")).Describe());
        File.WriteAllText(Path.Combine(fixture.Work, "Lib.ctrl"), "function Value() => 2\n");
        await fixture.WaitFor(() => instance.LastReload is { Applied: true }, 10);
        Assert.Equal("2", (await instance.Evaluate("Get()")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task ASingletonStartedAgainIsReloadedInsteadOfDuplicated()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Single.ctrl", "state x = 1\n\nfunction Name() => \"old\"\n\napplication\n  Name: \"Single\"\n  Singleton: true\n\nwindow MainWindow\n  Title: \"S\"\n  Text \"{x}\"\n");
        IInstance first = await fixture.Start(file);
        await first.Evaluate("x = 9");
        File.WriteAllText(file, "state x = 1\n\nfunction Name() => \"new\"\n\napplication\n  Name: \"Single\"\n  Singleton: true\n\nwindow MainWindow\n  Title: \"S\"\n  Text \"{x}\"\n");
        IInstance second = await fixture.Start(file);
        Assert.Same(first, second);
        Assert.Single(fixture.Manager.Instances);
        Assert.Equal("\"new\"", (await first.Evaluate("Name()")).Describe());
        Assert.Equal("9", (await first.Evaluate("x")).Describe());
        await first.Stop();
    }

    [Fact]
    public async Task ASingletonThatEndedStartsFresh()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Single.ctrl", "application\n  Singleton: true\n\nlet x = 1\n");
        IInstance first = await fixture.Start(file);
        await first.Wait();
        IInstance second = await fixture.Start(file);
        Assert.NotSame(first, second);
    }

    [Fact]
    public async Task RestartKeepsTheIdentifierAndStartsAFreshRun()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Restart.ctrl", "state x = 1\n\napplication\n  KeepAlive: true\n");
        IInstance instance = await fixture.Start(file);
        await instance.Evaluate("x = 5");
        string id = instance.Id;
        await instance.Restart();
        Assert.Equal(id, instance.Id);
        Assert.Equal(InstanceStatus.Running, instance.Status);
        Assert.Equal("1", (await instance.Evaluate("x")).Describe());
        await instance.Stop();
        Assert.Equal(InstanceStatus.Stopped, (await instance.Wait()).Status);
    }

    [Fact]
    public async Task WindowLevelStatesSurviveAReload()
    {
        await using RuntimeFixture fixture = new();
        string before = "window MainWindow\n  Title: \"W\"\n  state clicks = 0\n\n  Column\n    Text \"Clicks: {clicks}\"\n\n    Button \"+\" => clicks += 1\n      Name: PlusButton\n";
        string file = fixture.Write("WindowState.ctrl", before);
        IInstance instance = await fixture.Start(file);
        await Click(instance, "PlusButton");
        await Click(instance, "PlusButton");
        File.WriteAllText(file, before.Replace("Clicks:", "Pressed:", StringComparison.Ordinal));
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        Assert.Contains("MainWindow.clicks", report.StatesKept);
        Assert.Contains("Pressed: 2", await instance.Ui!.Outline(instance.UiRuntime!.Windows.Registry.Windows[0]));
        await Click(instance, "PlusButton");
        Assert.Contains("Pressed: 3", await instance.Ui!.Outline(instance.UiRuntime!.Windows.Registry.Windows[0]));
        await instance.Stop();
    }

    [Fact]
    public async Task ReloadingAnUnchangedFileIsAnAppliedNoOp()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Same.ctrl", counter);
        IInstance instance = await fixture.Start(file);
        await Click(instance, "PlusButton");
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied);
        Assert.Empty(report.FunctionsChanged);
        Assert.Empty(report.EntitiesAdded);
        Assert.Empty(report.EntitiesRemoved);
        Assert.Equal("1", (await instance.Evaluate("count")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task TheReportIsKeptOnTheInstance()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Report.ctrl", counter);
        IInstance instance = await fixture.Start(file);
        Assert.Null(instance.LastReload);
        ReloadReport report = await instance.Reload();
        Assert.Same(report, instance.LastReload);
        await instance.Stop();
    }

    [Fact]
    public async Task ARunningTimerKeepsRunningAcrossAReload()
    {
        await using RuntimeFixture fixture = new();
        string text = "state ticks = 0\n\ntimer Tick every 50Milliseconds => ticks += 1\n\napplication\n  KeepAlive: true\n";
        string file = fixture.Write("KeepTimer.ctrl", text);
        IInstance instance = await fixture.Start(file);
        await fixture.WaitFor(() => instance.Evaluate("ticks").AsTask().Result.Describe() != "0");
        File.WriteAllText(file, text + "\nfunction Extra() => 1\n");
        await instance.Reload();
        string before = (await instance.Evaluate("ticks")).Describe();
        await fixture.WaitFor(() => instance.Evaluate("ticks").AsTask().Result.Describe() != before);
        Assert.Equal("true", (await instance.Evaluate("Tick.IsRunning")).Describe());
        await instance.Stop();
    }

    private string Script(params string[] lines)
        => string.Join('\n', lines) + "\n\napplication\n  KeepAlive: true\n";

    private async Task<string> Value(IInstance instance, string code)
        => (await instance.Evaluate(code)).Describe();

    private async Task<ReloadReport> Change(IInstance instance, string file, string content)
    {
        File.WriteAllText(file, content);
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        return report;
    }

    [Theory]
    [InlineData("#203040", "#203040")]
    [InlineData("#405060", "#405060")]
    public async Task TheChosenThemeStaysChosenAndTakesItsNewDefinition(string color, string expected)
    {
        await using RuntimeFixture fixture = new();
        string Themed(string background) => $"theme Mine extends Dark\n  Background: {background}\n\non Start\n  UserInterface.SetTheme(Mine)\n\nwindow MainWindow\n  Column\n    Text \"hi\"\n";
        string file = fixture.Write("Themed.ctrl", Themed("#203040"));
        IInstance instance = await fixture.Start(file);

        await Change(instance, file, Themed(color));

        Assert.Contains(expected, await Value(instance, "Theme.Background"), StringComparison.OrdinalIgnoreCase);
        await instance.Stop();
    }

    [Fact]
    public async Task RecordsDeclaredAsBeforeAreStillTheSameRecords()
    {
        await using RuntimeFixture fixture = new();
        fixture.Write("Lib.ctrl", "record Part\n  Name: Text\n\nrecord Item\n  Parts: List<Part>\n  Next: Item? = null\n\nfunction Make(name) -> Item => Item([Part(name)])\n");
        string main = Script("import \"Lib\" as Lib", "state items: List<Lib.Item> = []", "state loose = null", "function Count(all: List<Lib.Item>) -> Integer => all.Length", "record Tag\n  Name: Text", "state tag: Tag? = null");
        string file = fixture.Write("Records.ctrl", main);
        IInstance instance = await fixture.Start(file);
        await instance.Evaluate("items = [Lib.Make(\"a\")]");
        await instance.Evaluate("loose = Lib.Make(\"a\")");
        await instance.Evaluate("tag = Tag(\"t\")");

        ReloadReport report = await Change(instance, file, main + "// changed\n");

        Assert.Empty(report.StatesReset);
        Assert.Equal("2", await Value(instance, "Count(items + [Lib.Make(\"b\")])"));
        Assert.Equal("true", await Value(instance, "loose == Lib.Make(\"a\")"));
        Assert.Equal("\"t\"", await Value(instance, "match tag\n  Tag(Name: name) => name\n  _ => \"no\""));
        await instance.Stop();
    }

    [Fact]
    public async Task ValuesOfAChangedRecordAreConvertedWhereverTheyAre()
    {
        await using RuntimeFixture fixture = new();
        string Records(string fields) => Script($"record Part\n  Name: Text{fields}", "record Box\n  Part: Part", "state parts: List<Part> = []", "state box: Box? = null", "state loose = null", "function First(all: List<Part>) -> Part => all[0]");
        string file = fixture.Write("Changed.ctrl", Records(string.Empty));
        IInstance instance = await fixture.Start(file);
        await instance.Evaluate("parts = [Part(\"a\")]");
        await instance.Evaluate("box = Box(Part(\"b\"))");
        await instance.Evaluate("loose = [Part(\"c\")]");

        ReloadReport report = await Change(instance, file, Records("\n  Size: Integer = 7"));

        Assert.Empty(report.StatesReset);
        Assert.Equal("7", await Value(instance, "First(parts).Size"));
        Assert.Equal("7", await Value(instance, "box.Part.Size"));
        Assert.Equal("7", await Value(instance, "First(loose).Size"));
        await instance.Stop();
    }

    [Fact]
    public async Task AStateOfARecordThatCannotBeConvertedStartsAfresh()
    {
        await using RuntimeFixture fixture = new();
        string Records(string fields) => Script($"record Part\n  Name: Text{fields}", "state parts: List<Part> = []");
        string file = fixture.Write("Required.ctrl", Records(string.Empty));
        IInstance instance = await fixture.Start(file);
        await instance.Evaluate("parts = [Part(\"a\")]");

        ReloadReport report = await Change(instance, file, Records("\n  Size: Integer"));

        Assert.Equal("parts", Assert.Single(report.StatesReset).Name);
        Assert.Equal("0", await Value(instance, "parts.Length"));
        await instance.Stop();
    }

    [Theory]
    [InlineData("First, Second")]
    [InlineData("First, Second, Third")]
    [InlineData("Zeroth, First, Second")]
    public async Task EnumerationMembersHeldAcrossAReloadStillCompare(string members)
    {
        await using RuntimeFixture fixture = new();
        string Pages(string names) => Script($"enumeration Page\n  {names.Replace(", ", "\n  ", StringComparison.Ordinal)}", "state page = Page.First", "state seen: List<Page> = []", "function Is(other: Page) -> Condition => other == Page.Second");
        string file = fixture.Write("Pages.ctrl", Pages("First, Second"));
        IInstance instance = await fixture.Start(file);
        await instance.Evaluate("page = Page.Second");
        await instance.Evaluate("seen = [Page.Second]");

        ReloadReport report = await Change(instance, file, Pages(members));

        Assert.Empty(report.StatesReset);
        Assert.Equal("true", await Value(instance, "Is(page)"));
        Assert.Equal("true", await Value(instance, "seen.Contains(Page.Second)"));
        await instance.Stop();
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n  Size: Integer = 7")]
    public async Task ARunningServiceCallsTheNewFunctionsAndWritesTheNewStates(string fields)
    {
        await using RuntimeFixture fixture = new();
        string Running(string record, string name) => Script($"record Part\n  Name: Text{record}", "state parts: List<Part> = []", "state beats = 0", $"function Fill()\n  parts = [Part(\"{name}\")]", "service Beat\n  while true\n    Fill()\n    beats += 1\n    Time.Sleep(20Milliseconds)");
        string file = fixture.Write("Service.ctrl", Running(string.Empty, "old"));
        IInstance instance = await fixture.Start(file);
        await fixture.WaitFor(() => Value(instance, "parts.Length").Result == "1");

        await Change(instance, file, Running(fields, "new"));
        await fixture.WaitFor(() => Value(instance, "parts.Length > 0 && parts[0].Name == \"new\"").Result == "true");
        await Change(instance, file, Running(fields, "newest"));

        await fixture.WaitFor(() => Value(instance, "parts.Length > 0 && parts[0].Name == \"newest\"").Result == "true");
        Assert.DoesNotContain(await fixture.Logs(instance), entry => entry.Level == "Error");
        await instance.Stop();
    }

    [Fact]
    public async Task ARejectedReloadLeavesTheRunningDeclarationsAlone()
    {
        await using RuntimeFixture fixture = new();
        string main = Script("enumeration Page\n  First\n  Second", "state page = Page.Second", "function Name() => \"old\"");
        string file = fixture.Write("Rejected.ctrl", main);
        IInstance instance = await fixture.Start(file);
        File.WriteAllText(file, main.Replace("\"old\"", "Missing()", StringComparison.Ordinal).Replace("  Second", "  Second\n  Third", StringComparison.Ordinal));

        ReloadReport report = await instance.Reload();

        Assert.False(report.Applied);
        Assert.Equal("\"old\"", await Value(instance, "Name()"));
        Assert.Equal("true", await Value(instance, "page == Page.Second"));
        await instance.Stop();
    }
}
