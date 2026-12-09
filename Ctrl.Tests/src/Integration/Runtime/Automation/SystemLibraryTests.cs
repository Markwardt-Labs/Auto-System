namespace Markwardt.ControlScript.Tests;

/// <summary>Runs the tests declared inside the libraries of System/Lib.</summary>
[Trait("Category", "Slow")]
public sealed class SystemLibraryTests : IAsyncLifetime
{
    private readonly AutomationHarness harness = new();

    public Task InitializeAsync()
        => Task.CompletedTask;

    public async Task DisposeAsync()
        => await harness.DisposeAsync();

    [Fact]
    public async Task TheTmuxLibraryPassesItsOwnTests()
    {
        string file = Path.Combine(Path.GetDirectoryName(UiHarness.Examples())!, "System", "Lib", "Tmux.ctrl");

        TestReport report = await harness.Run(file);

        Assert.NotEmpty(report.Results);
        Assert.All(report.Results, outcome => Assert.True(outcome.Passed, $"{outcome.Name}: {outcome.Message}"));
    }
}
