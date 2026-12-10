namespace Markwardt.AutoSystem.Tests;

public sealed class RescueChatTests : IDisposable
{
    public RescueChatTests()
    {
        paths = new RescuePaths { Data = folder.File("data"), Scripts = folder.File("System"), Factory = folder.File("factory") };
        provider.SetupGet(p => p.Id).Returns("claude");
        provider.SetupGet(p => p.DisplayName).Returns("Claude");
        provider.SetupGet(p => p.PreferredSettings).Returns(new Dictionary<string, string>());
        provider.Setup(p => p.CreateIsolatedProvider(It.IsAny<string>())).Returns(tool);
        credentials.Setup(c => c.GetApiKey("claude", It.IsAny<CancellationToken>())).ReturnsAsync("key");
    }

    private readonly TempFolder folder = new();
    private readonly RescuePaths paths;
    private readonly FakeRescueConsole console = new();
    private readonly FakePromptProvider tool = new();
    private readonly Mock<IAgentProvider> provider = new();
    private readonly Mock<IAgentCredentials> credentials = new();
    private readonly Mock<IAgentStore> agents = new();
    private readonly AgentEntry agent = new() { Id = "a", Name = "Claude", ProviderId = "claude", Settings = new Dictionary<string, string> { ["effort"] = "low" } };

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task ShowsWhatTheAgentDoesAndForgetsTheConversation()
    {
        tool.OnCreate = session => session.Reply(
            new PromptToolCallEvent { Id = "1", Name = "shell", Input = "{\"command\":\"ctrl check\"}" },
            new PromptToolResultEvent { Id = "1", Output = "bad line", IsError = true },
            new PromptMessageEvent { Text = "Fixed \e[31mit\e[0m." });

        await using (IRescueConversation conversation = await Chat().Open(agent))
        {
            await conversation.Say("it is broken", ["the briefing"]).WaitAsync(TimeSpan.FromSeconds(10));

            FakePromptSession session = Assert.Single(tool.Sessions);
            Assert.Equal("key", session.ApiKey);
            Assert.True(session.Configuration.EnableShell);
            Assert.True(session.Configuration.IsPersistent);
            Assert.Equal(RescueManual.Text, session.Configuration.Instructions);
            Assert.Equal("high", session.Configuration.ModelSettings["effort"]);
            Assert.Contains("$ ctrl check", console.Text);
            Assert.Contains("(failed) bad line", console.Text);
            Assert.Contains("Fixed it.", console.Text);
            Assert.False(conversation.Broken);
        }

        Assert.Empty(tool.Sessions);
    }

    [Fact]
    public async Task PutsTheAgentsQuestionToTheUserAndStopsOnEscape()
    {
        tool.OnCreate = session => session.Hang();
        await using IRescueConversation conversation = await Chat().Open(agent);
        bool escape = false;
        console.Interrupting = () => Interlocked.Exchange(ref escape, false);
        console.Lines.Enqueue("yes");

        Task turn = conversation.Say("restart?", []);
        string answer = await tool.Sessions[0].Configuration.Asker!("May I restart?", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        escape = true;
        await turn.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("yes", answer);
        Assert.Contains("The agent asks: May I restart?", console.Text);
        Assert.Contains("(Stopped.)", console.Text);
    }

    [Fact]
    public async Task ForcesAnAgentThatDoesNotStop()
    {
        Mock<IPromptSession> session = new() { DefaultValue = DefaultValue.Mock };
        session.SetupGet(s => s.State).Returns(PromptSessionState.Working);
        Mock<IPromptProvider> stuck = new();
        console.Interrupting = () => true;

        await using RescueConversation conversation = new(console, stuck.Object, session.Object);
        await conversation.Say("help", []).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(conversation.Broken);
        session.Verify(s => s.Interrupt(It.IsAny<CancellationToken>()));
        session.Verify(s => s.Dispose());
    }

    [Fact]
    public async Task RefusesAnAgentThatCannotRun()
    {
        tool.Models = [];

        await Assert.ThrowsAsync<InvalidOperationException>(() => Chat().Open(agent));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Chat().Open(agent with { ProviderId = "gone" }));
    }

    [Fact]
    public async Task DeletesConversationsLeftBehind()
    {
        agents.Setup(a => a.List(It.IsAny<CancellationToken>())).ReturnsAsync([agent, agent with { Id = "b", ProviderId = "gone" }]);
        await Chat().Clean();
        IPromptSession left = await tool.Create(new PromptSessionOptions { Model = tool.Models[0] });
        left.Configuration.Instructions = "x";
        await left.Send("hello");
        Directory.CreateDirectory(paths.Sessions);

        await Chat().Clean();

        Assert.Empty(tool.Sessions);
    }

    private RescueChat Chat()
        => new(console, new AgentProviders([provider.Object]), credentials.Object, agents.Object, paths);
}
