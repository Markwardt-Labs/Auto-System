namespace Markwardt.AutoSystem.Tests;

public sealed class AgentModelsTests
{
    public AgentModelsTests()
    {
        provider.SetupGet(p => p.Id).Returns("claude");
        provider.SetupGet(p => p.DownloadableModels).Returns([]);
        provider.SetupGet(p => p.PreferredSettings).Returns(new Dictionary<string, string>());
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        provider.Setup(p => p.CreateProvider()).Returns(tool);
        tool.Models = [new PromptModel { Id = "live", Name = "Live" }];
        credentials.Setup(c => c.GetApiKey("claude", It.IsAny<CancellationToken>())).ReturnsAsync("sk-test");
    }

    private readonly Mock<IAgentProvider> provider = new();
    private readonly Mock<IAgentCredentials> credentials = new();
    private readonly FakePromptProvider tool = new();

    [Fact]
    public async Task AnInstalledToolIsAskedForItsModelsWithTheApiKey()
    {
        IReadOnlyList<PromptModel> models = await new AgentModels(credentials.Object).List(provider.Object);

        Assert.Equal(["live"], models.Select(model => model.Id));
        Assert.Equal(["sk-test"], tool.Listings);
    }

    [Fact]
    public async Task AToolThatIsNotInstalledListsNothingAndIsNotAsked()
    {
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);

        Assert.Empty(await new AgentModels(credentials.Object).List(provider.Object));
        provider.Verify(p => p.CreateProvider(), Times.Never);
    }

    [Fact]
    public async Task AToolThatOffersNothingListsNothing()
    {
        tool.Models = [];

        Assert.Empty(await new AgentModels(credentials.Object).List(provider.Object));
    }

    [Fact]
    public async Task ModelsThatCanBeDownloadedAreListedAfterTheOnesTheToolOffers()
    {
        provider.SetupGet(p => p.DownloadableModels).Returns([new PromptModel { Id = "live", Name = "Duplicate" }, new PromptModel { Id = "later", Name = "Later" }]);

        IReadOnlyList<PromptModel> models = await new AgentModels(credentials.Object).List(provider.Object);

        Assert.Equal(["live", "later"], models.Select(model => model.Id));
        Assert.Equal("Live", models[0].Name);
    }

    [Fact]
    public async Task WithoutTheToolTheDownloadableModelsAreAllThereIs()
    {
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        provider.SetupGet(p => p.DownloadableModels).Returns([new PromptModel { Id = "later", Name = "Later" }]);

        Assert.Equal(["later"], (await new AgentModels(credentials.Object).List(provider.Object)).Select(model => model.Id));
    }

    [Fact]
    public void TheDefaultSettingsAreTheDefaultsOfEachSettingUnlessTheProviderPrefersAnotherValue()
    {
        provider.SetupGet(p => p.PreferredSettings).Returns(new Dictionary<string, string> { ["steps"] = "7", ["effort"] = "extreme" });
        PromptModel model = new()
        {
            Id = "m",
            Settings = [PromptModelSetting.Choose("effort", "Effort", ["low", "medium", "high"], "medium"), PromptModelSetting.Switch("fast", "Fast", true), PromptModelSetting.Count("steps", "Steps", 1, 9, 3)],
        };

        IReadOnlyDictionary<string, string> defaults = new AgentModels(credentials.Object).DefaultSettings(provider.Object, model);

        Assert.Equal("medium", defaults["effort"]);
        Assert.Equal("true", defaults["fast"]);
        Assert.Equal("7", defaults["steps"]);
        Assert.Empty(new AgentModels(credentials.Object).DefaultSettings(provider.Object, new PromptModel { Id = "none" }));
    }
}
