namespace Markwardt.AutoSystem.Tests;

public sealed class AgentSessionFactoryTests : IDisposable
{
    public AgentSessionFactoryTests()
    {
        claude.SetupGet(p => p.Id).Returns("claude");
        claude.SetupGet(p => p.DisplayName).Returns("Claude");
        claude.SetupGet(p => p.DefaultModel).Returns("sonnet");
        claude.SetupGet(p => p.PreferredSettings).Returns(claudePreferred);
        claude.Setup(p => p.CreateProvider()).Returns(claudeTool);
        codex.SetupGet(p => p.Id).Returns("codex");
        codex.SetupGet(p => p.DisplayName).Returns("Codex");
        codex.SetupGet(p => p.DefaultModel).Returns("gpt");
        codex.SetupGet(p => p.PreferredSettings).Returns(new Dictionary<string, string>());
        codex.Setup(p => p.CreateProvider()).Returns(codexTool);
        claudeTool.Models = [Model("sonnet"), Model("opus")];
        codexTool.Models = [Model("gpt"), Model("gpt-small")];
        context.SetupGet(c => c.Instructions).Returns("Context folder: /ctx.");
        AutoSystemPaths paths = new() { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") };
        store = new AgentStore(paths);
        sessionAgents = new SessionAgents(paths);
    }

    private readonly TempFolder folder = new();
    private readonly Dictionary<string, string> claudePreferred = [];
    private readonly Mock<IAgentProvider> claude = new();
    private readonly Mock<IAgentProvider> codex = new();
    private readonly FakePromptProvider claudeTool = new();
    private readonly FakePromptProvider codexTool = new();
    private readonly Mock<IAgentCredentials> credentials = new();
    private readonly QuestionQueue questions = new();
    private readonly Mock<ISessionStates> states = new();
    private readonly Mock<IContextFolder> context = new();
    private readonly AgentStore store;
    private readonly SessionAgents sessionAgents;

    private static PromptModel Model(string id)
        => new() { Id = id, Name = id, Settings = [PromptModelSetting.Choose("effort", "Effort", ["low", "medium", "high"], "medium")] };

    private static AgentEntry Entry(string id, string provider, string? model = null, params (string Key, string Value)[] settings)
        => new() { Id = id, Name = id, ProviderId = provider, ModelId = model, Settings = settings.ToDictionary(s => s.Key, s => s.Value) };

    private AgentSessionFactory Create()
        => new(new AgentProviders([claude.Object, codex.Object]), store, credentials.Object, sessionAgents, questions, new AppTools(Mock.Of<IAppLauncher>()), states.Object, context.Object);

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task NewSessionsGetTheStandardConfiguration()
    {
        await store.Save(Entry("main", "claude"));

        IPromptSession session = await Create().Create();

        IPromptSessionConfiguration configuration = session.Configuration;
        Assert.True(configuration.EnableShell);
        Assert.True(configuration.IsPersistent);
        Assert.Equal($"{MachineManual.Text}\n\nContext folder: /ctx.", configuration.Instructions);
        Assert.NotNull(configuration.Workspace);
        Assert.NotNull(configuration.Asker);
        Assert.Equal(["launch_app", "list_apps", "close_app", "complete_session"], configuration.Tools.Select(t => t.Name));
    }

    [Fact]
    public async Task TheCompleteSessionToolMarksTheSessionCompleted()
    {
        await store.Save(Entry("main", "claude"));
        IPromptSession session = await Create().Create();
        PromptTool tool = session.Configuration.Tools.Single(t => t.Name == "complete_session");
        await tool.Handler(JsonDocument.Parse("""{"reason":"opened the app"}""").RootElement, CancellationToken.None);
        states.Verify(s => s.Complete(session.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheAskerFeedsTheQuestionQueue()
    {
        await store.Save(Entry("main", "claude"));
        IPromptSession session = await Create().Create();
        Task<string> answer = session.Configuration.Asker!("Which keyboard layout?", CancellationToken.None);
        PendingQuestion question = Assert.Single(questions.Pending);
        Assert.Equal("Which keyboard layout?", question.Text);
        questions.Answer(question.Id, "us");
        Assert.Equal("us", await answer);
    }

    [Fact]
    public async Task WithoutAnAgentCreateAndLoadFail()
    {
        AgentSessionFactory factory = Create();
        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.Create());
        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.Load("anything"));
    }

    [Fact]
    public async Task EachProviderToolIsCreatedOnlyOnce()
    {
        await store.Save(Entry("main", "claude"));
        AgentSessionFactory factory = Create();
        await factory.Create();
        await factory.Create();
        claude.Verify(p => p.CreateProvider(), Times.Once);
    }

    [Fact]
    public async Task TheApiKeyOfTheAgentsProviderIsPassedToTheSession()
    {
        await store.Save(Entry("main", "claude"));
        credentials.Setup(c => c.GetApiKey("claude", It.IsAny<CancellationToken>())).ReturnsAsync("sk-test");
        FakePromptSession session = (FakePromptSession)await Create().Create();
        Assert.Equal("sk-test", session.ApiKey);
    }

    [Fact]
    public async Task ASessionWithoutAnAgentGivenRunsWithTheDefaultAgent()
    {
        await store.Save(Entry("first", "claude", "sonnet"));
        await store.Save(Entry("second", "codex", "gpt-small"));
        await store.SetDefault("second");

        IPromptSession session = await Create().Create();

        Assert.Equal("gpt-small", session.Configuration.Model?.Id);
        Assert.Same(codexTool, session.Provider);
    }

    [Fact]
    public async Task ASessionRunsWithTheAgentItIsGivenAndRemembersIt()
    {
        await store.Save(Entry("first", "claude", "sonnet"));
        await store.Save(Entry("second", "claude", "opus"));
        AgentSessionFactory factory = Create();

        IPromptSession session = await factory.Create(await store.Get("second"));

        Assert.Equal("opus", session.Configuration.Model?.Id);
        Assert.Equal("second", (await factory.GetAgent(session.Id))?.Id);
        Assert.Equal("second", await sessionAgents.Get(session.Id));
    }

    [Fact]
    public async Task AnAgentThatNamesNoModelOrAMissingOneRunsTheProvidersDefaultModel()
    {
        await store.Save(Entry("none", "claude"));
        await store.Save(Entry("missing", "claude", "gone"));
        AgentSessionFactory factory = Create();

        Assert.Equal("sonnet", (await factory.Create(await store.Get("none"))).Configuration.Model?.Id);
        Assert.Equal("sonnet", (await factory.Create(await store.Get("missing"))).Configuration.Model?.Id);
    }

    [Fact]
    public async Task WhenTheDefaultModelIsNotOfferedEitherTheFirstOneRuns()
    {
        claudeTool.Models = [Model("first"), Model("second")];
        await store.Save(Entry("main", "claude", "gone"));

        IPromptSession session = await Create().Create();

        Assert.Equal("first", session.Configuration.Model?.Id);
    }

    [Fact]
    public async Task AToolThatOffersNoModelFailsWithAClearMessage()
    {
        claudeTool.Models = [];
        await store.Save(Entry("main", "claude"));

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() => Create().Create());

        Assert.Contains("offers no model", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheValuesOfTheAgentsSettingsAreAppliedAndInvalidOnesAreIgnored()
    {
        await store.Save(Entry("main", "claude", "sonnet", ("effort", "high"), ("unknown", "x")));
        await store.Save(Entry("bad", "claude", "sonnet", ("effort", "extreme")));
        AgentSessionFactory factory = Create();

        IPromptSession high = await factory.Create(await store.Get("main"));
        IPromptSession fallback = await factory.Create(await store.Get("bad"));

        Assert.Equal("high", high.Configuration.ModelSettings["effort"]);
        Assert.DoesNotContain("unknown", high.Configuration.ModelSettings.Keys);
        Assert.Equal("medium", fallback.Configuration.ModelSettings["effort"]);
    }

    [Fact]
    public async Task TheProvidersPreferredValueIsUsedWhereTheAgentNamesNone()
    {
        claudePreferred["effort"] = "high";
        await store.Save(Entry("plain", "claude", "sonnet"));
        await store.Save(Entry("chosen", "claude", "sonnet", ("effort", "low")));
        await store.Save(Entry("refused", "claude", "sonnet"));
        AgentSessionFactory factory = Create();

        Assert.Equal("high", (await factory.Create(await store.Get("plain"))).Configuration.ModelSettings["effort"]);
        Assert.Equal("low", (await factory.Create(await store.Get("chosen"))).Configuration.ModelSettings["effort"]);
        claudePreferred["effort"] = "extreme";
        Assert.Equal("medium", (await factory.Create(await store.Get("refused"))).Configuration.ModelSettings["effort"]);
    }

    [Fact]
    public async Task AProviderWithoutAPreferredModelRunsTheFirstOneTheToolOffers()
    {
        claude.SetupGet(p => p.DefaultModel).Returns((string?)null);
        await store.Save(Entry("main", "claude"));

        IPromptSession session = await Create().Create();

        Assert.Equal("sonnet", session.Configuration.Model?.Id);
    }

    [Fact]
    public async Task AReopenedSessionRunsWithItsAgentAsItIsConfiguredNow()
    {
        await store.Save(Entry("main", "claude", "sonnet", ("effort", "low")));
        AgentSessionFactory factory = Create();
        IPromptSession created = await factory.Create();
        await store.Save(Entry("main", "claude", "opus", ("effort", "high")));

        IPromptSession loaded = await factory.Load(created.Id);

        Assert.Equal("opus", loaded.Configuration.Model?.Id);
        Assert.Equal("high", loaded.Configuration.ModelSettings["effort"]);
        Assert.Equal(["launch_app", "list_apps", "close_app", "complete_session"], loaded.Configuration.Tools.Select(t => t.Name));
    }

    [Fact]
    public async Task AReopenedSessionWhoseAgentWasDeletedRunsWithAnotherAgentOfItsProvider()
    {
        await store.Save(Entry("gone", "claude", "opus"));
        await store.Save(Entry("codex-main", "codex"));
        await store.Save(Entry("other", "claude", "sonnet"));
        AgentSessionFactory factory = Create();
        IPromptSession created = await factory.Create(await store.Get("gone"));
        await store.SetDefault("codex-main");
        await store.Delete("gone");

        IPromptSession loaded = await factory.Load(created.Id);

        Assert.Same(claudeTool, loaded.Provider);
        Assert.Equal("sonnet", loaded.Configuration.Model?.Id);
        Assert.Equal("other", await sessionAgents.Get(created.Id));
    }

    [Fact]
    public async Task AReopenedSessionOfAProviderWithoutAnyAgentCannotBeLoaded()
    {
        await store.Save(Entry("gone", "claude"));
        await store.Save(Entry("codex-main", "codex"));
        AgentSessionFactory factory = Create();
        IPromptSession created = await factory.Create(await store.Get("gone"));
        await store.SetDefault("codex-main");
        await store.Delete("gone");

        await Assert.ThrowsAsync<PromptSessionNotFoundException>(() => factory.Load(created.Id));
    }

    [Fact]
    public async Task AnOpenSessionCanSwitchToAnotherAgentOfItsProviderForTheRestOfTheChat()
    {
        await store.Save(Entry("fast", "claude", "sonnet", ("effort", "low")));
        await store.Save(Entry("deep", "claude", "opus", ("effort", "high")));
        AgentSessionFactory factory = Create();
        IPromptSession session = await factory.Create(await store.Get("fast"));

        await factory.Switch(session, (await store.Get("deep"))!);

        Assert.Equal("opus", session.Configuration.Model?.Id);
        Assert.Equal("high", session.Configuration.ModelSettings["effort"]);
        Assert.Equal("deep", (await factory.GetAgent(session.Id))?.Id);
    }

    [Fact]
    public async Task AConversationCannotSwitchToAnAgentOfAnotherProvider()
    {
        await store.Save(Entry("claude-main", "claude"));
        await store.Save(Entry("codex-main", "codex"));
        AgentSessionFactory factory = Create();
        IPromptSession session = await factory.Create(await store.Get("claude-main"));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => factory.Switch(session, store.Get("codex-main").Result!));

        Assert.Contains("another provider", error.Message, StringComparison.Ordinal);
        Assert.Equal("claude-main", (await factory.GetAgent(session.Id))?.Id);
    }

    [Fact]
    public async Task TheAgentOfASessionIsTheDefaultAgentWhenItIsNotKnown()
    {
        await store.Save(Entry("main", "claude"));

        Assert.Equal("main", (await Create().GetAgent("unknown-session"))?.Id);
    }

    [Fact]
    public async Task SessionsOfEveryProviderAreListedAndDeletedThroughTheirOwnProvider()
    {
        await store.Save(Entry("claude-main", "claude"));
        await store.Save(Entry("codex-main", "codex"));
        AgentSessionFactory factory = Create();
        IPromptSession first = await factory.Create(await store.Get("claude-main"));
        IPromptSession second = await factory.Create(await store.Get("codex-main"));
        await first.Send("hi");
        await second.Send("hi");

        Assert.Equal(new[] { first.Id, second.Id }.Order(), (await factory.List()).Select(info => info.Id).Order());

        await factory.Delete(second.Id);

        Assert.Equal([first.Id], (await factory.List()).Select(info => info.Id));
        Assert.Null(await sessionAgents.Get(second.Id));
    }

    [Fact]
    public void TheManualTellsTheAgentAboutTheTools()
    {
        Assert.Contains("launch_app", MachineManual.Text, StringComparison.Ordinal);
        Assert.Contains("auto-windows", MachineManual.Text, StringComparison.Ordinal);
        Assert.Contains("systemd-run", MachineManual.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryToolSchemaHasAPropertiesObjectBecauseSomeModelServersRejectOtherwise()
    {
        foreach (PromptTool tool in new AppTools(Mock.Of<IAppLauncher>()).Create())
        {
            Assert.Equal(JsonValueKind.Object, tool.InputSchema.GetProperty("properties").ValueKind);
        }
    }
}
