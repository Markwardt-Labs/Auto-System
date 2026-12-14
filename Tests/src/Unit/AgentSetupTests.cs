namespace Markwardt.AutoSystem.Tests;

public sealed class AgentSetupTests : IDisposable
{
    public AgentSetupTests()
    {
        provider.SetupGet(p => p.Id).Returns("claude");
        provider.SetupGet(p => p.DisplayName).Returns("Claude");
        provider.SetupGet(p => p.RequiresSignIn).Returns(true);
        provider.Setup(p => p.EstimateInstallSeconds()).Returns(40);
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        provider.Setup(p => p.HasModel(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(false, null, null));
        store = new AgentStore(new AutoSystemPaths { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") });
        settings.Setup(s => s.Load(It.IsAny<CancellationToken>())).ReturnsAsync(stored);
        settings.Setup(s => s.Update(It.IsAny<Func<AgentSettings, bool>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Func<AgentSettings, bool> change, CancellationToken _) => change(stored));
        provisioner.Setup(p => p.WhenReady(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        provisioner.SetupGet(p => p.Log).Returns([]);
    }

    private readonly TempFolder folder = new();
    private readonly AgentStore store;
    private readonly Mock<IAgentProvider> provider = new();
    private readonly Mock<IAgentSettingsStore> settings = new();
    private readonly Mock<IBrowserProvisioner> provisioner = new();
    private readonly Mock<ISignInService> signIn = new();
    private readonly AgentSettings stored = new();

    private IAgentSetup Create()
        => new IAgentSetup.Factory(new AgentProviders([provider.Object]), store, new AgentCredentials(settings.Object), provisioner.Object, signIn.Object, TimeProvider.System).Create();

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public void AFreshFlowStartsAtTheChoiceOfProviders()
    {
        IAgentSetup setup = Create();

        Assert.Equal(AgentSetupStep.ChooseProvider, setup.Step);
        Assert.Null(setup.Provider);
        Assert.Null(setup.Created);
    }

    [Fact]
    public async Task ChoosingAProviderInstallsItAndAsksForASignIn()
    {
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        provider.Setup(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Callback<Action<string>, CancellationToken>((onLine, _) => onLine("downloading"))
            .ReturnsAsync(true);
        IAgentSetup setup = Create();

        await setup.ChooseProvider("claude");

        Assert.Equal(AgentSetupStep.SignIn, setup.Step);
        Assert.Same(provider.Object, setup.Provider);
        Assert.Contains("downloading", setup.Log);
        Assert.Equal(["Web browser", "Claude"], setup.Preparation.Select(item => item.Name));
        Assert.All(setup.Preparation, item => Assert.Equal(PreparationState.Done, item.State));
    }

    [Fact]
    public async Task AnInstalledProviderIsNotInstalledAgain()
    {
        IAgentSetup setup = Create();

        await setup.ChooseProvider("claude");

        provider.Verify(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AProviderThatNeedsNoSignInGoesStraightToTheModelPage()
    {
        provider.SetupGet(p => p.RequiresSignIn).Returns(false);
        IAgentSetup setup = Create();

        await setup.ChooseProvider("claude");

        Assert.Equal(AgentSetupStep.ChooseModel, setup.Step);
    }

    [Fact]
    public async Task AProviderThatIsAlreadySignedInGoesStraightToTheModelPage()
    {
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(true, "claude.ai", "max"));
        IAgentSetup setup = Create();

        await setup.ChooseProvider("claude");

        Assert.Equal(AgentSetupStep.ChooseModel, setup.Step);
    }

    [Fact]
    public async Task AnUnknownProviderIsRefused()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Create().ChooseProvider("nope"));
    }

    [Fact]
    public async Task TheInstallWaitsForTheBrowserBeforeTheProvider()
    {
        TaskCompletionSource ready = new();
        provisioner.Setup(p => p.WhenReady(It.IsAny<CancellationToken>())).Returns(ready.Task);
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        provider.Setup(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        IAgentSetup setup = Create();

        Task choosing = setup.ChooseProvider("claude");
        await Task.Delay(100);

        Assert.Equal(AgentSetupStep.Install, setup.Step);
        Assert.True(setup.Busy);
        Assert.Equal("Installing the web browser", setup.CurrentTask);
        provider.Verify(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()), Times.Never);

        ready.SetResult();
        await choosing;

        Assert.Equal(AgentSetupStep.SignIn, setup.Step);
        provider.Verify(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InstallProgressLinesMoveThePercentAndTheTaskAndStayOutOfTheLog()
    {
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        provider.Setup(p => p.EstimateInstallSeconds()).Returns(100);
        string? taskSeen = null;
        int percentSeen = -1;
        IAgentSetup? created = null;
        provider.Setup(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Callback<Action<string>, CancellationToken>((onLine, _) =>
            {
                onLine("@progress 60 Downloading the tool");
                taskSeen = created!.CurrentTask;
                percentSeen = created.Percent;
                onLine("\u001b[0;31mplain line\u001b[0m");
            })
            .ReturnsAsync(true);
        created = Create();

        await created.ChooseProvider("claude");

        Assert.Equal("Downloading the tool", taskSeen);
        Assert.InRange(percentSeen, 40, 80);
        Assert.DoesNotContain("@progress 60 Downloading the tool", created.Log);
        Assert.Contains("plain line", created.Log);
    }

    [Fact]
    public async Task AFailedInstallStaysOnTheInstallPageWithAnErrorAndCanBeRetriedOrChanged()
    {
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        int attempts = 0;
        provider.Setup(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => ++attempts > 1);
        IAgentSetup setup = Create();

        await setup.ChooseProvider("claude");
        Assert.Equal(AgentSetupStep.Install, setup.Step);
        Assert.Contains("could not be installed", setup.Error, StringComparison.Ordinal);
        Assert.Equal(PreparationState.Failed, setup.Preparation[1].State);

        await setup.RetryInstall();
        Assert.Equal(2, attempts);
        Assert.Null(setup.Error);
        Assert.Equal(AgentSetupStep.SignIn, setup.Step);

        await setup.ChangeProvider();
        Assert.Equal(AgentSetupStep.ChooseProvider, setup.Step);
    }

    [Fact]
    public async Task AFailureInTheWorkIsShownOnTheInstallPage()
    {
        provisioner.Setup(p => p.WhenReady(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("no space left"));
        IAgentSetup setup = Create();

        await setup.ChooseProvider("claude");

        Assert.Equal(AgentSetupStep.Install, setup.Step);
        Assert.Contains("no space left", setup.Error, StringComparison.Ordinal);
        Assert.False(setup.Busy);
    }

    [Fact]
    public async Task AnApiKeyThatPassesTheTestIsStoredAndContinuesToTheModelPage()
    {
        provider.Setup(p => p.CreateProvider()).Returns(new FakePromptProvider());
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");

        await setup.UseApiKey("sk-test");

        Assert.Equal("sk-test", stored.ApiKeys["claude"]);
        Assert.Equal(AgentSetupStep.ChooseModel, setup.Step);
    }

    [Fact]
    public async Task AnApiKeyThatFailsTheTestIsRejected()
    {
        FakePromptProvider tool = new();
        tool.FailTests("bad key");
        provider.Setup(p => p.CreateProvider()).Returns(tool);
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");

        await setup.UseApiKey("nope");

        Assert.Empty(stored.ApiKeys);
        Assert.Equal(AgentSetupStep.SignIn, setup.Step);
        Assert.Contains("bad key", setup.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFinishedSubscriptionSignInMovesOnToTheModelPage()
    {
        TaskCompletionSource<bool> completion = new();
        Mock<ISignInSession> session = new();
        session.SetupGet(s => s.Completion).Returns(completion.Task);
        session.Setup(s => s.DisposeAsync()).Returns(ValueTask.CompletedTask);
        signIn.Setup(s => s.Begin(provider.Object)).Returns(session.Object);
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");

        await setup.BeginLogin();
        Assert.Same(session.Object, setup.Login);
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(true, "claude.ai", "max"));
        completion.SetResult(true);
        for (int i = 0; i < 100 && setup.Step != AgentSetupStep.ChooseModel; i++)
        {
            await Task.Delay(20);
        }

        Assert.Equal(AgentSetupStep.ChooseModel, setup.Step);
    }

    [Fact]
    public async Task ASignInThatEndsWithoutLoggingInShowsAnError()
    {
        TaskCompletionSource<bool> completion = new();
        Mock<ISignInSession> session = new();
        session.SetupGet(s => s.Completion).Returns(completion.Task);
        session.Setup(s => s.DisposeAsync()).Returns(ValueTask.CompletedTask);
        signIn.Setup(s => s.Begin(provider.Object)).Returns(session.Object);
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");
        await setup.BeginLogin();

        completion.SetResult(false);
        for (int i = 0; i < 100 && setup.Error is null; i++)
        {
            await Task.Delay(20);
        }

        Assert.Contains("did not finish", setup.Error, StringComparison.Ordinal);
        Assert.Equal(AgentSetupStep.SignIn, setup.Step);
        Assert.Null(setup.Login);
    }

    [Fact]
    public async Task FinishingCreatesTheAgentWithItsNameModelAndSettingsAndItIsTheDefault()
    {
        provider.SetupGet(p => p.RequiresSignIn).Returns(false);
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");

        await setup.Finish("Deep", "opus", new Dictionary<string, string> { ["effort"] = "high" });

        Assert.Equal(AgentSetupStep.Done, setup.Step);
        AgentEntry entry = Assert.Single(await store.List());
        Assert.Equal(setup.Created!.Id, entry.Id);
        Assert.Equal("Deep", entry.Name);
        Assert.Equal("claude", entry.ProviderId);
        Assert.Equal("opus", entry.ModelId);
        Assert.Equal("high", entry.Settings["effort"]);
        Assert.Equal(entry.Id, (await store.GetDefault())?.Id);
    }

    [Fact]
    public async Task AModelThatIsNotThereYetIsDownloadedFirstWithProgress()
    {
        provider.SetupGet(p => p.RequiresSignIn).Returns(false);
        provider.Setup(p => p.HasModel("later", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        int percentSeen = -1;
        string? taskSeen = null;
        IAgentSetup? created = null;
        provider.Setup(p => p.PrepareModel("later", It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Callback<string, Action<string>, CancellationToken>((_, onLine, _) =>
            {
                onLine("@progress 40 Downloading later");
                percentSeen = created!.Percent;
                taskSeen = created.CurrentTask;
            })
            .ReturnsAsync(true);
        created = Create();
        await created.ChooseProvider("claude");

        await created.Finish("Later", "later", new Dictionary<string, string>());

        Assert.Equal(40, percentSeen);
        Assert.Equal("Downloading later", taskSeen);
        Assert.Equal(AgentSetupStep.Done, created.Step);
        Assert.Single(await store.List());
    }

    [Fact]
    public async Task AFailedDownloadKeepsTheModelPageAndCreatesNoAgent()
    {
        provider.SetupGet(p => p.RequiresSignIn).Returns(false);
        provider.Setup(p => p.HasModel(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        provider.Setup(p => p.PrepareModel(It.IsAny<string>(), It.IsAny<Action<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");

        await setup.Finish("Later", "later", new Dictionary<string, string>());

        Assert.Equal(AgentSetupStep.ChooseModel, setup.Step);
        Assert.Contains("could not be downloaded", setup.Error, StringComparison.Ordinal);
        Assert.Empty(await store.List());
    }

    [Fact]
    public async Task AnAgentWithoutAModelIsSavedWithTheProvidersDefault()
    {
        provider.SetupGet(p => p.RequiresSignIn).Returns(false);
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");

        await setup.Finish("Plain", null, new Dictionary<string, string>());

        Assert.Null((await store.List()).Single().ModelId);
        provider.Verify(p => p.HasModel(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EditingStartsAtTheModelPageWithTheProviderLockedAndSavesOverTheSameAgent()
    {
        AgentEntry existing = new() { Id = "keep", Name = "Mine", ProviderId = "claude", ModelId = "sonnet" };
        await store.Save(existing);
        await store.Save(new AgentEntry { Id = "other", Name = "Other", ProviderId = "claude" });
        IAgentSetup setup = Create();

        await setup.Edit(existing);

        Assert.Equal(AgentSetupStep.ChooseModel, setup.Step);
        Assert.Same(provider.Object, setup.Provider);
        Assert.Same(existing, setup.Editing);

        await setup.Finish("Renamed", "opus", new Dictionary<string, string>());

        Assert.Equal(["keep", "other"], (await store.List()).Select(agent => agent.Id));
        Assert.Equal("Renamed", (await store.Get("keep"))?.Name);
        Assert.Equal("opus", (await store.Get("keep"))?.ModelId);
        Assert.Equal(AgentSetupStep.Done, setup.Step);
    }

    [Fact]
    public async Task EditingAnAgentWhoseProviderIsGoneShowsAnError()
    {
        IAgentSetup setup = Create();

        await setup.Edit(new AgentEntry { Id = "x", Name = "Lost", ProviderId = "gone" });

        Assert.Null(setup.Provider);
        Assert.Contains("not available", setup.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ResettingGoesBackToTheChoiceOfProvidersAndForgetsEverything()
    {
        IAgentSetup setup = Create();
        await setup.ChooseProvider("claude");
        await setup.Finish("A", null, new Dictionary<string, string>());

        await setup.Reset();

        Assert.Equal(AgentSetupStep.ChooseProvider, setup.Step);
        Assert.Null(setup.Provider);
        Assert.Null(setup.Created);
        Assert.Null(setup.Editing);
        Assert.Empty(setup.Log);
        Assert.Empty(setup.Preparation);
    }

    [Fact]
    public async Task EveryChangeIsAnnounced()
    {
        IAgentSetup setup = Create();
        int changes = 0;
        setup.Changed += () => changes++;

        await setup.ChooseProvider("claude");

        Assert.True(changes >= 3);
    }
}
