namespace Markwardt.ControlScript.Tests;

internal sealed class AgentsHarness : IDisposable
{
    public AgentsHarness(bool isolated = false)
    {
        Provider.SetupGet(item => item.Id).Returns("claude");
        Provider.SetupGet(item => item.DisplayName).Returns("Claude");
        Provider.SetupGet(item => item.Vendor).Returns("Anthropic");
        Provider.SetupGet(item => item.TermsUrl).Returns("https://example.com/terms");
        Provider.SetupGet(item => item.Badge).Returns("C");
        Provider.SetupGet(item => item.Detail).Returns("Signs in with a subscription");
        Provider.SetupGet(item => item.ApiKeyHint).Returns("sk-ant-...");
        Provider.SetupGet(item => item.RequiresSignIn).Returns(true);
        Provider.SetupGet(item => item.DefaultModel).Returns("sonnet");
        Provider.Setup(item => item.GetAuthStatus(It.IsAny<CancellationToken>())).ReturnsAsync(new AutoSystem.AgentAuthStatus(true, "claude.ai", "Max"));
        Provider.Setup(item => item.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Providers = new AutoSystem.AgentProviders([Provider.Object]);
        Services.SetupGet(item => item.Agents).Returns(Agents.Object);
        Services.SetupGet(item => item.Providers).Returns(Providers);
        Services.SetupGet(item => item.Credentials).Returns(Credentials.Object);
        Services.SetupGet(item => item.Models).Returns(Models.Object);
        Lazy<AutoSystem.IAgentService> service = new(() => new AutoSystem.AgentService(Factory.Object, Names.Object, States.Object, Agents.Object, Questions));
        Services.SetupGet(item => item.AgentService).Returns(() => service.Value);
        Services.SetupGet(item => item.Setups).Returns(Setups.Object);
        Services.SetupGet(item => item.FirstRun).Returns(FirstRun.Object);
        Services.SetupGet(item => item.LockPassword).Returns(LockPassword.Object);
        Services.SetupGet(item => item.Runner).Returns(Runner.Object);
        Services.SetupGet(item => item.Paths).Returns(new AutoSystem.AutoSystemPaths { DataDirectory = Folder.Combine("data"), SetupDirectory = Folder.Combine("setup"), CompositorSocket = Folder.Combine("socket"), RuntimeDirectory = Folder.Combine("run") });
        States.Setup(item => item.Completed(It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<string, DateTimeOffset>());
        Agents.Setup(item => item.List(It.IsAny<CancellationToken>())).ReturnsAsync([Agent]);
        Agents.Setup(item => item.GetDefault(It.IsAny<CancellationToken>())).ReturnsAsync(Agent);
        Agents.Setup(item => item.Get(Agent.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Agent);
        Session.SetupGet(item => item.Id).Returns("s1");
        Session.SetupGet(item => item.Output).Returns(Output);
        Session.SetupGet(item => item.State).Returns(LiveAi.PromptSessionState.Waiting);
        Factory.Setup(item => item.Create(It.IsAny<AutoSystem.AgentEntry?>(), It.IsAny<CancellationToken>())).ReturnsAsync(Session.Object);
        Factory.Setup(item => item.Load("s1", It.IsAny<CancellationToken>())).ReturnsAsync(Session.Object);
        Factory.Setup(item => item.GetAgent("s1", It.IsAny<CancellationToken>())).ReturnsAsync(Agent);
        new AgentsLibrary(Host.Accessor, new Lazy<IAutoSystemServices>(() => Services.Object)).Register(Script.Registry);
        new StreamLibrary().Register(Script.Registry);
        Context = Host.Context(isolated: isolated);
    }

    public UnitHost Host { get; } = new();

    public ScriptHarness Script { get; } = new();

    public TemporaryFolder Folder { get; } = new();

    public IInstanceContext Context { get; }

    public AutoSystem.AgentEntry Agent { get; } = new() { Id = "a1", Name = "Claude", ProviderId = "claude", ModelId = "sonnet", Settings = new Dictionary<string, string> { ["effort"] = "high" } };

    public Mock<IAutoSystemServices> Services { get; } = new();

    public Mock<AutoSystem.IAgentProvider> Provider { get; } = new();

    public AutoSystem.IAgentProviders Providers { get; }

    public Mock<AutoSystem.IAgentStore> Agents { get; } = new();

    public Mock<AutoSystem.IAgentCredentials> Credentials { get; } = new();

    public Mock<AutoSystem.IAgentModels> Models { get; } = new();

    public Mock<AutoSystem.IAgentSessionFactory> Factory { get; } = new();

    public Mock<AutoSystem.ISessionNames> Names { get; } = new();

    public Mock<AutoSystem.ISessionStates> States { get; } = new();

    public Mock<AutoSystem.IAgentSetup.IFactory> Setups { get; } = new();

    public Mock<AutoSystem.IFirstRun> FirstRun { get; } = new();

    /// <summary>Gets the mock of the lock password.</summary>
    public Mock<AutoSystem.ILockPassword> LockPassword { get; } = new();

    public Mock<AutoSystem.IProcessRunner> Runner { get; } = new();

    public Mock<LiveAi.IPromptSession> Session { get; } = new();

    public FakeObservable<LiveAi.PromptEvent> Output { get; } = new();

    public AutoSystem.QuestionQueue Questions { get; } = new();

    public async Task<ScriptValue> Run(string body, IInstanceContext? on = null)
    {
        using IDisposable scope = Host.Accessor.Enter(on ?? Context);
        return await Script.Run(body);
    }

    public async Task<string> Eval(string expression)
        => (await Run($"return {expression}")).Describe();

    public void Dispose()
    {
        Context.Stop().AsTask().GetAwaiter().GetResult();
        Folder.Dispose();
    }
}
