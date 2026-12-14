namespace Markwardt.AutoSystem.Tests;

public sealed class AgentCredentialsTests
{
    public AgentCredentialsTests()
    {
        store.Setup(s => s.Load(It.IsAny<CancellationToken>())).ReturnsAsync(settings);
        store.Setup(s => s.Save(It.IsAny<AgentSettings>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        store.Setup(s => s.Update(It.IsAny<Func<AgentSettings, bool>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Func<AgentSettings, bool> change, CancellationToken _) => change(settings));
        provider.SetupGet(p => p.Id).Returns("claude");
        provider.SetupGet(p => p.RequiresSignIn).Returns(true);
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(false, null, null));
    }

    private readonly Mock<IAgentSettingsStore> store = new();
    private readonly Mock<IAgentProvider> provider = new();
    private readonly AgentSettings settings = new();

    [Fact]
    public async Task APromptlessProviderIsAlwaysSignedIn()
    {
        provider.SetupGet(p => p.RequiresSignIn).Returns(false);

        Assert.True(await new AgentCredentials(store.Object).IsSignedIn(provider.Object));
        provider.Verify(p => p.GetAuthStatus(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AStoredKeyOrALoggedInToolMeansSignedIn()
    {
        AgentCredentials credentials = new(store.Object);
        Assert.False(await credentials.IsSignedIn(provider.Object));

        settings.ApiKeys["claude"] = "sk-test";
        Assert.True(await credentials.IsSignedIn(provider.Object));

        settings.ApiKeys.Clear();
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(true, "claude.ai", "max"));
        Assert.True(await credentials.IsSignedIn(provider.Object));
    }

    [Fact]
    public async Task KeysAreKeptPerProvider()
    {
        settings.ApiKeys["claude"] = "sk-claude";
        AgentCredentials credentials = new(store.Object);

        Assert.Equal("sk-claude", await credentials.GetApiKey("claude"));
        Assert.Null(await credentials.GetApiKey("codex"));
    }

    [Fact]
    public async Task AKeyThatWorksIsSavedForItsProviderOnly()
    {
        FakePromptProvider tool = new();
        provider.Setup(p => p.CreateProvider()).Returns(tool);
        settings.ApiKeys["codex"] = "sk-codex";

        string? problem = await new AgentCredentials(store.Object).SaveApiKey(provider.Object, "sk-new");

        Assert.Null(problem);
        Assert.Equal("sk-new", settings.ApiKeys["claude"]);
        Assert.Equal("sk-codex", settings.ApiKeys["codex"]);
        Assert.Equal(["sk-new"], tool.Tests);
        store.Verify(s => s.Save(It.IsAny<AgentSettings>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AKeyThatFailsTheTestIsNotSavedAndTheReasonIsGiven()
    {
        FakePromptProvider tool = new();
        tool.FailTests("bad key");
        provider.Setup(p => p.CreateProvider()).Returns(tool);

        string? problem = await new AgentCredentials(store.Object).SaveApiKey(provider.Object, "nope");

        Assert.Contains("bad key", problem, StringComparison.Ordinal);
        Assert.Empty(settings.ApiKeys);
        store.Verify(s => s.Update(It.IsAny<Func<AgentSettings, bool>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task KeysSavedAtTheSameTimeByTwoProgramsAreBothKept()
    {
        using TempFolder folder = new();
        AutoSystemPaths paths = new() { DataDirectory = folder.Path, SetupDirectory = folder.Path, CompositorSocket = folder.File("sock") };
        Task<string?>[] saving = [.. Enumerable.Range(0, 8).Select(number =>
        {
            Mock<IAgentProvider> one = new();
            one.SetupGet(p => p.Id).Returns($"provider{number}");
            one.Setup(p => p.CreateProvider()).Returns(new FakePromptProvider());
            return new AgentCredentials(new AgentSettingsStore(paths)).SaveApiKey(one.Object, "key");
        })];

        await Task.WhenAll(saving);

        Assert.Equal(8, (await new AgentSettingsStore(paths).Load()).ApiKeys.Count);
    }
}
