namespace Markwardt.AutoSystem.Tests;

/// <summary>An agent service over real files and fake agent tool sessions, which can be restarted over the same files.</summary>
internal sealed class AgentServiceFixture : IAsyncDisposable
{
    public AgentServiceFixture()
    {
        Paths = new() { DataDirectory = Folder.File("data"), SetupDirectory = Folder.File("setup"), CompositorSocket = Folder.File("none"), RuntimeDirectory = Folder.File("run") };
        provider.SetupGet(item => item.Id).Returns("claude");
        provider.SetupGet(item => item.DisplayName).Returns("Claude");
        provider.SetupGet(item => item.PreferredSettings).Returns(new Dictionary<string, string>());
        provider.Setup(item => item.CreateProvider()).Returns(Tool);
        Tool.OnCreate = session => session.ReplyWith(prompt => [new PromptMessageEvent { Text = "done: " + prompt.Text }]);
    }

    private readonly Mock<IAgentProvider> provider = new();
    private readonly List<AgentService> services = [];

    public TempFolder Folder { get; } = new();

    public AutoSystemPaths Paths { get; }

    public FakePromptProvider Tool { get; } = new();

    public QuestionQueue Questions { get; private set; } = new();

    public TurnStore Turns => new(Paths);

    public SessionNames Names => new(Paths);

    public FakePromptSession Session(string id)
        => Tool.Sessions.Single(session => session.Id == id);

    /// <summary>Builds a service as a newly started program would.</summary>
    public async Task<AgentService> Build()
    {
        AgentStore agents = new(Paths);
        if ((await agents.List()).Count == 0)
        {
            await agents.Save(new AgentEntry { Id = "main", Name = "Main", ProviderId = "claude" });
        }

        Questions = new(Paths.Questions);
        SessionStates states = new(Paths, TimeProvider.System);
        ContextFolder context = new(Paths, new AgentProviders([provider.Object]), agents);
        AgentSessionFactory factory = new(new AgentProviders([provider.Object]), agents, Mock.Of<IAgentCredentials>(), new SessionAgents(Paths), Questions, new AppTools(Mock.Of<IAppLauncher>()), states, context);
        AgentService service = new(factory, new SessionNames(Paths), states, agents, Questions, new TurnStore(Paths));
        services.Add(service);
        return service;
    }

    public static async Task Until(Func<bool> condition)
    {
        long started = Stopwatch.GetTimestamp();
        while (!condition())
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "Timed out.");
            await Task.Delay(10);
        }
    }

    public static async Task Until(Func<Task<bool>> condition)
    {
        long started = Stopwatch.GetTimestamp();
        while (!await condition())
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "Timed out.");
            await Task.Delay(10);
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (AgentService service in services)
        {
            await service.DisposeAsync();
        }

        Folder.Dispose();
    }
}
