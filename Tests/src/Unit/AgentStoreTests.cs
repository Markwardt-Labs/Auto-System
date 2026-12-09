namespace Markwardt.AutoSystem.Tests;

public sealed class AgentStoreTests : IDisposable
{
    public AgentStoreTests()
    {
        paths = new AutoSystemPaths { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") };
        store = new AgentStore(paths);
    }

    private readonly TempFolder folder = new();
    private readonly AutoSystemPaths paths;
    private readonly AgentStore store;

    private static AgentEntry Entry(string id, string provider = "claude", string? model = null)
        => new() { Id = id, Name = id.ToUpperInvariant(), ProviderId = provider, ModelId = model };

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task TheFirstAgentBecomesTheDefaultAndLaterOnesDoNot()
    {
        await store.Save(Entry("a"));
        await store.Save(Entry("b"));

        Assert.Equal(["a", "b"], (await store.List()).Select(agent => agent.Id));
        Assert.Equal("a", (await store.GetDefault())?.Id);
    }

    [Fact]
    public async Task SavingAnAgentWithAKnownIdentifierReplacesItInPlace()
    {
        await store.Save(Entry("a"));
        await store.Save(Entry("b"));

        await store.Save(Entry("a", "codex", "gpt"));

        IReadOnlyList<AgentEntry> agents = await store.List();
        Assert.Equal(["a", "b"], agents.Select(agent => agent.Id));
        Assert.Equal("codex", agents[0].ProviderId);
        Assert.Equal("gpt", (await store.Get("a"))?.ModelId);
    }

    [Fact]
    public async Task TheDefaultCanBeChangedButNotToAnUnknownAgent()
    {
        await store.Save(Entry("a"));
        await store.Save(Entry("b"));

        await store.SetDefault("b");

        Assert.Equal("b", (await store.GetDefault())?.Id);
        await Assert.ThrowsAsync<ArgumentException>(() => store.SetDefault("nope"));
    }

    [Fact]
    public async Task DeletingTheDefaultMakesTheFirstRemainingAgentTheDefault()
    {
        await store.Save(Entry("a"));
        await store.Save(Entry("b"));
        await store.Save(Entry("c"));
        await store.SetDefault("b");

        Assert.True(await store.Delete("b"));

        Assert.Equal(["a", "c"], (await store.List()).Select(agent => agent.Id));
        Assert.Equal("a", (await store.GetDefault())?.Id);
    }

    [Fact]
    public async Task TheLastAgentAndUnknownAgentsCannotBeDeleted()
    {
        await store.Save(Entry("a"));

        Assert.False(await store.Delete("a"));
        Assert.Single(await store.List());

        await store.Save(Entry("b"));
        Assert.False(await store.Delete("nope"));
        Assert.Equal(2, (await store.List()).Count);
    }

    [Fact]
    public async Task ThereIsNoDefaultWithoutAgents()
    {
        Assert.Null(await store.GetDefault());
        Assert.Null(await store.Get("a"));
        Assert.Empty(await store.List());
    }

    [Fact]
    public async Task ChangesAreAnnouncedExceptFailedOnes()
    {
        int changes = 0;
        store.Changed += () => changes++;

        await store.Save(Entry("a"));
        await store.Save(Entry("b"));
        await store.SetDefault("b");
        await store.Delete("a");
        Assert.Equal(4, changes);

        await store.Delete("b");
        await store.Delete("nope");
        Assert.Equal(4, changes);
    }

    [Fact]
    public async Task AgentsWithTheirSettingsSurviveARestart()
    {
        await store.Save(Entry("a") with { Settings = new Dictionary<string, string> { ["effort"] = "high" } });
        await store.Save(Entry("b", "local", "ollama/gemma4:e4b"));
        await store.SetDefault("b");

        AgentStore reopened = new(paths);

        Assert.Equal("high", (await reopened.Get("a"))?.Settings["effort"]);
        Assert.Equal("b", (await reopened.GetDefault())?.Id);
        Assert.Equal("ollama/gemma4:e4b", (await reopened.Get("b"))?.ModelId);
    }

    [Fact]
    public async Task ADefaultThatPointsAtNothingFallsBackToTheFirstAgent()
    {
        Directory.CreateDirectory(paths.DataDirectory);
        await File.WriteAllTextAsync(paths.Agents, """{"agents":[{"id":"a","name":"A","providerId":"claude"}],"defaultId":"gone"}""");

        Assert.Equal("a", (await store.GetDefault())?.Id);
    }

    [Fact]
    public async Task ConcurrentSavesDoNotLoseAgents()
    {
        await Task.WhenAll(Enumerable.Range(0, 20).Select(index => store.Save(Entry($"agent{index}"))));

        Assert.Equal(20, (await store.List()).Count);
    }
}
