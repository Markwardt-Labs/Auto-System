namespace Markwardt.AutoSystem.Tests;

public sealed class FirstRunTests : IDisposable
{
    public FirstRunTests()
    {
        provider.SetupGet(p => p.Id).Returns("claude");
        provider.SetupGet(p => p.DisplayName).Returns("Claude");
        provider.SetupGet(p => p.RequiresSignIn).Returns(true);
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(false, null, null));
        store = new AgentStore(new AutoSystemPaths { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") });
        settings.Setup(s => s.Load(It.IsAny<CancellationToken>())).ReturnsAsync(stored);
        state.Setup(s => s.Load(It.IsAny<CancellationToken>())).ReturnsAsync(setupState);
        network.Setup(n => n.Devices(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        lockPassword.Setup(l => l.Set(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        readyCheck.Setup(r => r.Run(It.IsAny<IPromptSession>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ReadyResult(true, "ok"));
        provisioner.SetupGet(p => p.Log).Returns([]);
        agentSetup.SetupGet(a => a.Step).Returns(AgentSetupStep.ChooseProvider);
    }

    private readonly TempFolder folder = new();
    private readonly AgentStore store;
    private readonly Mock<INetworkManager> network = new();
    private readonly Mock<IAgentProvider> provider = new();
    private readonly Mock<IAgentSetup> agentSetup = new();
    private readonly Mock<IAgentSettingsStore> settings = new();
    private readonly Mock<ISetupStateStore> state = new();
    private readonly Mock<ISetupOrchestrator> orchestrator = new();
    private readonly Mock<IAgentSessionFactory> sessions = new();
    private readonly Mock<IPowerController> power = new();
    private readonly Mock<IBrowserProvisioner> provisioner = new();
    private readonly Mock<ILockPassword> lockPassword = new();
    private readonly Mock<IAgentReadyCheck> readyCheck = new();
    private readonly Mock<ISessionNames> names = new();
    private readonly Mock<ISessionStates> states = new();
    private readonly AgentSettings stored = new();
    private readonly SetupState setupState = new();

    private FirstRun Create()
        => new(network.Object, new AgentProviders([provider.Object]), store, new AgentCredentials(settings.Object), state.Object, orchestrator.Object, sessions.Object, power.Object, provisioner.Object, lockPassword.Object, readyCheck.Object, agentSetup.Object, names.Object, states.Object);

    private async Task SaveAgent()
        => await store.Save(new AgentEntry { Id = "first", Name = "Claude", ProviderId = "claude" });

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task StartsOnTheNetworkPageForAFreshMachine()
    {
        FirstRun flow = Create();
        await flow.Start();
        Assert.Equal(FirstRunStep.Network, flow.Step);
    }

    [Fact]
    public async Task ACompletedSetupGoesStraightToDone()
    {
        setupState.Complete = true;
        FirstRun flow = Create();
        await flow.Start();
        Assert.Equal(FirstRunStep.Done, flow.Step);
    }

    [Fact]
    public async Task ResumesAtSetupWhenTheDefaultAgentsProviderIsInstalledAndSignedIn()
    {
        await SaveAgent();
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(true, "claude.ai", "max"));
        FirstRun flow = Create();
        await flow.Start();
        Assert.Equal(FirstRunStep.Setup, flow.Step);
    }

    [Fact]
    public async Task AnAgentWhoseProviderIsNotInstalledStartsAtTheNetworkPage()
    {
        await SaveAgent();
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        FirstRun flow = Create();
        await flow.Start();
        Assert.Equal(FirstRunStep.Network, flow.Step);
    }

    [Fact]
    public async Task OfflineKeepsTheNetworkPageAndExplainsMissingFirmware()
    {
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        FirstRun flow = Create();
        await flow.ConfirmNetwork();
        Assert.Equal(FirstRunStep.Network, flow.Step);
        Assert.Contains("firmware", flow.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GoingOnlineMakesTheBrowserInstallNow()
    {
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        FirstRun flow = Create();
        await flow.ConfirmNetwork();
        provisioner.Verify(p => p.CheckNow(), Times.Once);
    }

    [Fact]
    public async Task OnlineMovesToThePasswordPage()
    {
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        FirstRun flow = Create();
        await flow.ConfirmNetwork();
        Assert.Equal(FirstRunStep.Password, flow.Step);
        Assert.Null(flow.Error);
    }

    [Fact]
    public async Task ThePasswordIsSavedAndSkippingLeavesNoneAndBothMoveToTheAgent()
    {
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        FirstRun flow = Create();
        await flow.ConfirmNetwork();
        await flow.SetPassword(string.Empty);
        Assert.Equal(FirstRunStep.Password, flow.Step);
        Assert.NotNull(flow.Error);

        await flow.SetPassword("secret");
        lockPassword.Verify(l => l.Set("secret", It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(FirstRunStep.Agent, flow.Step);

        FirstRun skipping = Create();
        await skipping.ConfirmNetwork();
        skipping.SkipPassword();
        Assert.Equal(FirstRunStep.Agent, skipping.Step);
        lockPassword.Verify(l => l.Set(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheAgentFlowIsTheOneThatWasGiven()
    {
        FirstRun flow = Create();
        await flow.Start();

        Assert.Same(agentSetup.Object, flow.Agent);
    }

    [Fact]
    public async Task WhenTheFirstAgentIsCreatedTheSetupBegins()
    {
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        FirstRun flow = Create();
        await flow.Start();
        await flow.ConfirmNetwork();
        flow.SkipPassword();
        int changes = 0;
        flow.Changed += () => changes++;

        agentSetup.SetupGet(a => a.Step).Returns(AgentSetupStep.Install);
        agentSetup.Raise(a => a.Changed += null);
        Assert.Equal(FirstRunStep.Agent, flow.Step);
        Assert.Equal(1, changes);

        agentSetup.SetupGet(a => a.Step).Returns(AgentSetupStep.Done);
        agentSetup.Raise(a => a.Changed += null);
        Assert.Equal(FirstRunStep.Setup, flow.Step);
    }

    [Fact]
    public async Task TheSetupPercentAndTaskFollowTheOrchestrator()
    {
        await SaveAgent();
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(true, "claude.ai", "max"));
        FirstRun flow = Create();
        await flow.Start();
        Assert.Equal(FirstRunStep.Setup, flow.Step);
        Assert.Equal("Starting", flow.CurrentTask);

        orchestrator.SetupGet(o => o.Percent).Returns(37);
        orchestrator.Raise(o => o.Progress += null, new SetupProgress(3, 5, "03-audio", "Sound", SetupPhase.Started, null));
        Assert.Equal(37, flow.Percent);
        Assert.Equal("Sound", flow.CurrentTask);

        orchestrator.Raise(o => o.Progress += null, new SetupProgress(3, 5, "03-audio", "Sound", SetupPhase.Working, null, "installing wireplumber"));
        Assert.Equal("Sound: installing wireplumber", flow.CurrentTask);

        orchestrator.Raise(o => o.Progress += null, new SetupProgress(3, 5, "03-audio", "Sound", SetupPhase.Succeeded, "done"));
        Assert.Equal("Sound", flow.CurrentTask);
    }

    [Fact]
    public async Task SetupRunsInASessionAndFinishesTheFlow()
    {
        FakePromptSession session = new();
        sessions.Setup(s => s.Create(It.IsAny<AgentEntry?>(), It.IsAny<CancellationToken>())).ReturnsAsync(session);
        orchestrator.Setup(o => o.Run(session, It.IsAny<CancellationToken>())).ReturnsAsync(SetupOutcome.Completed);
        FirstRun flow = Create();
        await flow.RunSetup();
        Assert.Equal(FirstRunStep.Done, flow.Step);
        Assert.True(session.IsDisposed);
        names.Verify(n => n.Set(session.Id, "Computer setup", It.IsAny<CancellationToken>()), Times.Once);
        sessions.Verify(f => f.Escalate(session, It.IsAny<CancellationToken>()), Times.Once);
        states.Verify(s => s.Complete(session.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ASetupThatIsRunningIsNotStartedASecondTime()
    {
        FakePromptSession session = new();
        sessions.Setup(s => s.Create(It.IsAny<AgentEntry?>(), It.IsAny<CancellationToken>())).ReturnsAsync(session);
        TaskCompletionSource<SetupOutcome> outcome = new();
        orchestrator.Setup(o => o.Run(session, It.IsAny<CancellationToken>())).Returns(outcome.Task);
        FirstRun flow = Create();
        List<Task> again = [];
        flow.Changed += () =>
        {
            if (again.Count == 0)
            {
                again.Add(Task.CompletedTask);
                again.Add(flow.RunSetup());
            }
        };

        Task running = flow.RunSetup();
        await flow.RunSetup();
        outcome.SetResult(SetupOutcome.Completed);
        await running;
        await Task.WhenAll(again);

        orchestrator.Verify(o => o.Run(It.IsAny<IPromptSession>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ARebootOutcomeRestartsTheMachine()
    {
        FakePromptSession session = new();
        sessions.Setup(s => s.Create(It.IsAny<AgentEntry?>(), It.IsAny<CancellationToken>())).ReturnsAsync(session);
        orchestrator.Setup(o => o.Run(session, It.IsAny<CancellationToken>())).ReturnsAsync(SetupOutcome.RebootRequired);
        FirstRun flow = Create();
        await flow.RunSetup();
        power.Verify(p => p.Reboot(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AFailedSetupShowsTheAgentsExplanation()
    {
        FakePromptSession session = new();
        sessions.Setup(s => s.Create(It.IsAny<AgentEntry?>(), It.IsAny<CancellationToken>())).ReturnsAsync(session);
        orchestrator.Setup(o => o.Run(session, It.IsAny<CancellationToken>())).ReturnsAsync(SetupOutcome.Failed);
        setupState.FailureSummary = "the driver would not install";
        FirstRun flow = Create();
        await flow.RunSetup();
        Assert.Equal(FirstRunStep.Setup, flow.Step);
        Assert.Equal("the driver would not install", flow.Error);
    }

    [Fact]
    public async Task AnAgentThatIsNotReadyStopsTheSetupBeforeItsFirstStep()
    {
        await SaveAgent();
        provider.Setup(p => p.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AgentAuthStatus(true, "claude.ai", "max"));
        Mock<IPromptSession> session = new();
        session.SetupGet(s => s.Output).Returns(Mock.Of<IObservable<PromptEvent>>(o => o.Subscribe(It.IsAny<IObserver<PromptEvent>>()) == Mock.Of<IDisposable>()));
        session.Setup(s => s.DisposeAsync()).Returns(ValueTask.CompletedTask);
        sessions.Setup(s => s.Create(It.IsAny<AgentEntry?>(), It.IsAny<CancellationToken>())).ReturnsAsync(session.Object);
        readyCheck.Setup(r => r.Run(session.Object, It.IsAny<CancellationToken>())).ReturnsAsync(new ReadyResult(false, "sudo asked for a password"));
        FirstRun flow = Create();
        await flow.Start();
        await flow.RunSetup();

        Assert.Contains("sudo asked for a password", flow.Error, StringComparison.Ordinal);
        orchestrator.Verify(o => o.Run(It.IsAny<IPromptSession>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
