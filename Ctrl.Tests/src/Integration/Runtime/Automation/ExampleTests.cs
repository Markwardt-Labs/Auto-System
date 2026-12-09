namespace Markwardt.ControlScript.Tests;

public sealed record ExampleResult(string Name, bool Passed, string? Kind, string? Message, string? Location, int Screenshots, TimeSpan Duration);

public sealed class ExampleTestsFixture : IAsyncLifetime
{
    private readonly AutomationHarness harness = new();

    public Dictionary<string, IReadOnlyList<ExampleResult>> Reports { get; } = [];

    public async Task InitializeAsync()
    {
        foreach (string relative in ExampleTests.Files)
        {
            TestReport report = await harness.Run(Path.Combine(new ToolingExamples().Directory, relative));
            Reports[relative] = [.. report.Results.Select(result => new ExampleResult(result.Name, result.Passed, result.Kind, result.Message, result.Location, result.Screenshots.Count, result.Duration))];
        }
    }

    public async Task DisposeAsync()
        => await harness.DisposeAsync();
}

[Trait("Category", "Slow")]
public sealed class ExampleTests(ExampleTestsFixture fixture) : IClassFixture<ExampleTestsFixture>
{
    public static string[] Files { get; } = ["Language/Testing.ctrl", "Todo.ctrl", "DiskUsage.ctrl"];

    public static TheoryData<string, string> Tests { get; } = new()
    {
        { "Language/Testing.ctrl", "TypingAnItemAndPressingEnterAddsIt" },
        { "Language/Testing.ctrl", "AddButtonUsesTheSectionAndUrgentFlag" },
        { "Language/Testing.ctrl", "SelectingARowMovesTheSelection" },
        { "Language/Testing.ctrl", "AnEmptyNameIsRejected" },
        { "Language/Testing.ctrl", "TheTimerSyncsOnceEveryFiveMinutes" },
        { "Language/Testing.ctrl", "AFailedSyncShowsTheErrorAndDoubleClickClearsIt" },
        { "Language/Testing.ctrl", "SavedListsFromAnOlderVersionStillLoad" },
        { "Todo.ctrl", "AddingATodoClearsTheDraft" },
        { "Todo.ctrl", "TypingAndPressingEnterAddsATodo" },
        { "Todo.ctrl", "ClearingRemovesOnlyFinishedTodos" },
        { "DiskUsage.ctrl", "ListsTheMountedDisks" },
        { "DiskUsage.ctrl", "ARefreshReplacesTheList" },
    };

    [Theory]
    [InlineData("Language/Testing.ctrl", 7)]
    [InlineData("Todo.ctrl", 3)]
    [InlineData("DiskUsage.ctrl", 2)]
    public void EveryTestOfTheExampleRuns(string file, int count)
        => Assert.Equal(count, fixture.Reports[file].Count);

    [Theory]
    [MemberData(nameof(Tests))]
    public void TheExampleTestPasses(string file, string name)
    {
        ExampleResult outcome = fixture.Reports[file].Single(result => result.Name == name);

        Assert.True(outcome.Passed, $"{outcome.Kind}: {outcome.Message} ({outcome.Location})");
    }

    [Theory]
    [MemberData(nameof(Tests))]
    public void ThePassingExampleTestHasNoScreenshotAndAPositiveDuration(string file, string name)
    {
        ExampleResult outcome = fixture.Reports[file].Single(result => result.Name == name);

        Assert.Equal(0, outcome.Screenshots);
        Assert.True(outcome.Duration > TimeSpan.Zero);
    }

    [Theory]
    [InlineData("Language/Testing.ctrl")]
    [InlineData("Todo.ctrl")]
    [InlineData("DiskUsage.ctrl")]
    public void TheReportOfTheExamplePasses(string file)
        => Assert.All(fixture.Reports[file], result => Assert.True(result.Passed, result.Message));

    [Theory]
    [InlineData("Language/Testing.ctrl")]
    [InlineData("Todo.ctrl")]
    [InlineData("DiskUsage.ctrl")]
    public void ResultsFollowTheDeclarationOrder(string file)
    {
        string[] declared = [.. File.ReadAllLines(Path.Combine(new ToolingExamples().Directory, file)).Where(line => line.StartsWith("test ", StringComparison.Ordinal)).Select(line => line[5..].Trim())];

        Assert.Equal(declared, fixture.Reports[file].Select(result => result.Name));
    }
}
