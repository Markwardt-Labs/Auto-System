namespace Markwardt.AutoSystem.Tests;

public sealed class ContextFolderTests
{
    private static AutoSystemPaths Paths(TempFolder folder)
        => new() { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") };

    private static IAgentProviders Catalog(string? globalFile)
    {
        Mock<IAgentProvider> agent = new();
        agent.SetupGet(a => a.Id).Returns("claude");
        agent.SetupGet(a => a.GlobalInstructionsFile).Returns(globalFile);
        return new AgentProviders([agent.Object]);
    }

    private static IAgentStore Used(params string[] providerIds)
    {
        Mock<IAgentStore> store = new();
        store.Setup(x => x.List(It.IsAny<CancellationToken>())).ReturnsAsync([.. providerIds.Select((id, index) => new AgentEntry { Id = $"agent{index}", Name = $"Agent {index}", ProviderId = id })]);
        return store.Object;
    }

    [Fact]
    public async Task OnlyTheProvidersOfTheAgentsGetAGlobalInstructionFile()
    {
        using TempFolder folder = new();
        Mock<IAgentProvider> claude = new();
        claude.SetupGet(a => a.Id).Returns("claude");
        claude.SetupGet(a => a.GlobalInstructionsFile).Returns(folder.File("claude/CLAUDE.md"));
        Mock<IAgentProvider> codex = new();
        codex.SetupGet(a => a.Id).Returns("codex");
        codex.SetupGet(a => a.GlobalInstructionsFile).Returns(folder.File("codex/AGENTS.md"));
        AgentProviders providers = new([claude.Object, codex.Object]);

        await new ContextFolder(Paths(folder), providers, Used("codex", "codex")).Prepare();
        Assert.True(File.Exists(folder.File("codex/AGENTS.md")));
        Assert.False(File.Exists(folder.File("claude/CLAUDE.md")));

        await new ContextFolder(Paths(folder), providers, Used("claude", "codex")).Prepare();
        Assert.True(File.Exists(folder.File("claude/CLAUDE.md")));
    }

    [Fact]
    public async Task PrepareCreatesTheFolderWithStartingNotesAndKeepsExistingOnes()
    {
        using TempFolder folder = new();
        ContextFolder context = new(Paths(folder), Catalog(null), Used("claude"));
        await context.Prepare();
        Assert.True(File.Exists(Path.Combine(context.Directory, "README.md")));
        Assert.Contains("rules.md", File.ReadAllText(Path.Combine(context.Directory, "README.md")), StringComparison.Ordinal);

        File.WriteAllText(Path.Combine(context.Directory, "rules.md"), "# User rules\n\nAlways say hello.\n");
        await context.Prepare();
        Assert.Contains("Always say hello.", File.ReadAllText(Path.Combine(context.Directory, "rules.md")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheGlobalInstructionFileGetsTheRulesAndIsUpdatedInPlace()
    {
        using TempFolder folder = new();
        string global = folder.File("home/.claude/CLAUDE.md");
        Directory.CreateDirectory(Path.GetDirectoryName(global)!);
        File.WriteAllText(global, "My own notes.\n");
        ContextFolder context = new(Paths(folder), Catalog(global), Used("claude"));

        await context.Prepare();
        await context.Prepare();

        string text = File.ReadAllText(global);
        Assert.StartsWith("My own notes.", text, StringComparison.Ordinal);
        Assert.Contains(context.Directory, text, StringComparison.Ordinal);
        Assert.Contains("dark mode", text, StringComparison.Ordinal);
        Assert.Equal(1, text.Split("auto-system:begin").Length - 1);
    }

    [Fact]
    public void TheInstructionsPointToTheContextFolderAndTheUserRules()
    {
        using TempFolder folder = new();
        ContextFolder context = new(Paths(folder), Catalog(null), Used("claude"));
        Assert.Contains($"{context.Directory}/rules.md", context.Instructions, StringComparison.Ordinal);
        Assert.Contains("add, remove, change or list rules", context.Instructions, StringComparison.Ordinal);
    }
}
