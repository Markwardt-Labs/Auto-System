namespace Markwardt.ControlScript.Tests;

public sealed record ScenarioResult(bool Passed, string? Kind, string? Message, string? Location);

public sealed class ScenarioFixture : IAsyncLifetime
{
    private readonly List<AutomationHarness> harnesses = [];

    public IReadOnlyDictionary<string, ScenarioResult> Results { get; private set; } = new Dictionary<string, ScenarioResult>();

    public int Count { get; private set; }

    public async Task InitializeAsync()
    {
        IEnumerable<IReadOnlyList<(string Name, string Body, string Failure)>> chunks = ScenarioApp.Scenarios.Chunk(Math.Max(1, ScenarioApp.Scenarios.Count / 6 + 1)).Select(chunk => (IReadOnlyList<(string Name, string Body, string Failure)>)chunk);
        TestReport[] reports = await Task.WhenAll(chunks.Select(Run));
        Count = reports.Sum(report => report.Results.Count);
        Results = reports.SelectMany(report => report.Results).ToDictionary(result => result.Name, result => new ScenarioResult(result.Passed, result.Kind, result.Message, result.Location));
    }

    public async Task DisposeAsync()
    {
        foreach (AutomationHarness harness in harnesses)
        {
            await harness.DisposeAsync();
        }
    }

    private async Task<TestReport> Run(IReadOnlyList<(string Name, string Body, string Failure)> scenarios)
    {
        AutomationHarness harness = new();
        lock (harnesses)
        {
            harnesses.Add(harness);
        }

        string source = ScenarioApp.Prelude + string.Join("\n\n", scenarios.Select(scenario => $"test {scenario.Name}\n" + string.Join('\n', scenario.Body.Split('\n').Select(line => "  " + line)))) + "\n";
        return await harness.RunSource(source, timeout: TimeSpan.FromSeconds(60));
    }
}

[Trait("Category", "Slow")]
public sealed class ScenarioTests(ScenarioFixture fixture) : IClassFixture<ScenarioFixture>
{
    public static TheoryData<string> Names { get; } = [.. ScenarioApp.Scenarios.Select(scenario => scenario.Name)];

    [Fact]
    public void EveryScenarioRan()
        => Assert.Equal(ScenarioApp.Scenarios.Count, fixture.Count);

    [Fact]
    public void ScenarioNamesAreUnique()
        => Assert.Equal(ScenarioApp.Scenarios.Count, ScenarioApp.Scenarios.Select(scenario => scenario.Name).Distinct().Count());

    [Theory]
    [MemberData(nameof(Names))]
    public void TheScenarioBehavesAsSpecified(string name)
    {
        (string _, string _, string failure) = ScenarioApp.Scenarios.Single(scenario => scenario.Name == name);
        ScenarioResult outcome = fixture.Results[name];

        if (failure.Length == 0)
        {
            Assert.True(outcome.Passed, $"{outcome.Kind}: {outcome.Message} ({outcome.Location})");
            return;
        }

        Assert.False(outcome.Passed);
        Assert.Contains(failure, outcome.Message);
    }
}
