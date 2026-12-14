namespace Markwardt.AutoSystem.Tests;

public sealed class RescueAppTests
{
    public RescueAppTests()
    {
        provider.SetupGet(p => p.Id).Returns("claude");
        provider.SetupGet(p => p.DisplayName).Returns("Claude Code");
        agents.Setup(a => a.List(It.IsAny<CancellationToken>())).ReturnsAsync([first, second]);
        agents.Setup(a => a.GetDefault(It.IsAny<CancellationToken>())).ReturnsAsync(second);
        wizard.Setup(w => w.Ready(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        briefings.Setup(b => b.Build(false, It.IsAny<CancellationToken>())).ReturnsAsync(new RescueBriefing(["The desktop is not running."], "briefing"));
        chat.Setup(c => c.Open(It.IsAny<AgentEntry>(), It.IsAny<CancellationToken>())).Returns<AgentEntry, CancellationToken>((entry, _) =>
        {
            Mock<IRescueConversation> conversation = new();
            conversation.Setup(c => c.Say(It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
                .Callback<string, IReadOnlyList<string>, CancellationToken>((text, notes, _) => said.Add($"{entry.Name}: {text} [{string.Join('|', notes)}]"));
            opened.Add(conversation);
            return Task.FromResult(conversation.Object);
        });
        reset.Setup(r => r.Differences()).Returns([new ScriptDifference("Shell.ctrl", ScriptChange.Changed)]);
        reset.Setup(r => r.Reset(It.IsAny<CancellationToken>())).ReturnsAsync(["Shell.ctrl"]);
    }

    private readonly AgentEntry first = new() { Id = "1", Name = "First", ProviderId = "claude" };
    private readonly AgentEntry second = new() { Id = "2", Name = "Second", ProviderId = "claude" };
    private readonly FakeRescueConsole console = new();
    private readonly Mock<IAgentStore> agents = new();
    private readonly Mock<IAgentProvider> provider = new();
    private readonly Mock<IBriefingBuilder> briefings = new();
    private readonly Mock<IAgentWizard> wizard = new();
    private readonly Mock<INetworkMenu> menu = new();
    private readonly Mock<INetworkManager> network = new();
    private readonly Mock<IRescueChat> chat = new();
    private readonly Mock<IScriptHistory> history = new();
    private readonly Mock<IScriptReset> reset = new();
    private readonly Mock<IRepairNotes> notes = new();
    private readonly Mock<ISnapshots> snapshots = new();
    private readonly List<Mock<IRescueConversation>> opened = [];
    private readonly List<string> said = [];

    [Fact]
    public async Task EnterTalksToTheDefaultAgentAndTheBriefingGoesOnce()
    {
        await Run("", "help", "", "  ", null, "more", "/quit");

        Assert.Equal(["Second: help [briefing]", "Second: more []"], said);
        Assert.Contains("! The desktop is not running.", console.Text);
        Assert.Contains(">2. Second (Claude Code)", console.Text);
        Assert.Equal(1, console.Unlocks);
        opened.Single().Verify(c => c.DisposeAsync());
    }

    [Fact]
    public async Task SwitchingAgentsStartsANewConversation()
    {
        await Run("1", "one", "/agents", "9", "2", "two", "/exit");

        Assert.Equal(["First: one [briefing]", "Second: two [briefing]"], said);
        Assert.Equal(2, opened.Count);
        opened[0].Verify(c => c.DisposeAsync());
    }

    [Fact]
    public async Task ResetAsksFirstAndTellsTheAgent()
    {
        await Run("", "/reset", "n", "/reset", "y", "what now", "/quit");

        reset.Verify(r => r.Reset(It.IsAny<CancellationToken>()), Times.Once);
        history.Verify(h => h.Record(It.IsAny<CancellationToken>()), Times.Exactly(2));
        notes.Verify(n => n.Add(It.Is<string>(text => text.Contains("restored Shell.ctrl")), It.IsAny<CancellationToken>()));
        Assert.Equal("Second: what now [briefing|Note: the user just ran /reset (restored Shell.ctrl).]", said.Single());
        Assert.Contains("Shell.ctrl (changed)", console.Text);
    }

    [Fact]
    public async Task ResetAsksAgainWhenTheHistoryCannotBeSaved()
    {
        reset.Setup(r => r.Differences()).Returns([]);
        reset.Setup(r => r.Reset(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        history.Setup(h => h.Record(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("full"));

        await Run("/reset", "y", "n", "/reset", "y", "y", "/quit");

        reset.Verify(r => r.Reset(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Repair the ownership", string.Join('\n', console.Prompts));
        Assert.Contains("The reset could not be written down: full", console.Text);
    }

    [Fact]
    public async Task UndoShowsWhatChangedAsksAndTellsTheAgent()
    {
        snapshots.Setup(s => s.List(It.IsAny<CancellationToken>())).ReturnsAsync([new Snapshot { Id = "20261213-1", Taken = DateTimeOffset.UnixEpoch, Label = "install a printer" }]);
        snapshots.Setup(s => s.Changes("20261213-1", It.IsAny<CancellationToken>())).ReturnsAsync("package added cups");

        await Run("", "/undo", "1", "n", "/undo", "", "/undo", "1", "y", "what now", "/quit");

        snapshots.Verify(s => s.Restore("20261213-1", It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("package added cups", console.Text);
        Assert.Contains("Restart the computer", console.Text);
        notes.Verify(n => n.Add(It.Is<string>(text => text.Contains("install a printer")), It.IsAny<CancellationToken>()));
        Assert.Contains("the user just ran /undo", said.Single());
    }

    [Fact]
    public async Task UndoSaysWhenNothingWasSaved()
    {
        snapshots.Setup(s => s.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await Run("", "/undo", "/quit");

        Assert.Contains("There is no saved state", console.Text);
        snapshots.Verify(s => s.Restore(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CommandsWorkWithoutAnAgent()
    {
        agents.Setup(a => a.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Run("hello", "/help", "/network", "/nothing", "/quit");

        menu.Verify(m => m.Show(It.IsAny<CancellationToken>()), Times.Exactly(2));
        wizard.Verify(w => w.Add(It.IsAny<CancellationToken>()));
        Assert.Contains("Choose an agent first", console.Text);
        Assert.Contains("There is no such command.", console.Text);
        Assert.Contains("/reset", console.Text);
        Assert.Empty(said);
    }

    [Fact]
    public async Task AddsAnAgentFromTheList()
    {
        AgentEntry added = new() { Id = "3", Name = "Third", ProviderId = "claude" };
        wizard.SetupSequence(w => w.Add(It.IsAny<CancellationToken>())).ReturnsAsync((AgentEntry?)null).ReturnsAsync(added);

        await Run("a", "a", "hi", "/quit");

        Assert.Equal(["Third: hi [briefing]"], said);
    }

    [Fact]
    public async Task CommandsAtTheListAndFailuresDoNotEndTheApp()
    {
        chat.Setup(c => c.Open(It.IsAny<AgentEntry>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("no model"));
        wizard.SetupSequence(w => w.Ready(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(false).ReturnsAsync(true);

        await Run("/network", "1", "2", "hello", "/quit");

        menu.Verify(m => m.Show(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("That did not work: no model", console.Text);
    }

    [Fact]
    public async Task SaysWhenNothingLooksWrongAndQuitsFromTheList()
    {
        briefings.Setup(b => b.Build(false, It.IsAny<CancellationToken>())).ReturnsAsync(new RescueBriefing([], ""));

        await Run("/quit");

        Assert.Contains("Nothing looks wrong at first sight.", console.Text);
        Assert.Empty(opened);
    }

    private async Task Run(params string?[] lines)
    {
        foreach (string? line in lines)
        {
            console.Lines.Enqueue(line);
        }

        RescueApp app = new(console, agents.Object, new AgentProviders([provider.Object]), briefings.Object, wizard.Object, menu.Object, network.Object, chat.Object, history.Object, reset.Object, notes.Object, snapshots.Object, false);
        await app.Run().WaitAsync(TimeSpan.FromSeconds(10));
    }

    private Mock<IAgentService> Shell()
    {
        Mock<IAgentService> shell = new();
        shell.Setup(s => s.Questions(It.IsAny<CancellationToken>())).ReturnsAsync([new PendingQuestion(7, "Which printer?", DateTimeOffset.UnixEpoch, "s1")]);
        shell.Setup(s => s.List(It.IsAny<CancellationToken>())).ReturnsAsync([new SessionSummary { Id = "s1", Name = "Printer" }, new SessionSummary { Id = "s0", Name = "Old", CompletedAt = DateTimeOffset.UnixEpoch }]);
        shell.Setup(s => s.History("s1", It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([new AgentEvent { Session = "s1", Kind = "input", Text = "set up the printer" }, new AgentEvent { Session = "s1", Kind = "message", Text = "Looking." }]);
        return shell;
    }

    private async Task RunWith(IAgentService? shell, params string?[] lines)
    {
        foreach (string? line in lines)
        {
            console.Lines.Enqueue(line);
        }

        RescueApp app = new(console, agents.Object, new AgentProviders([provider.Object]), briefings.Object, wizard.Object, menu.Object, network.Object, chat.Object, history.Object, reset.Object, notes.Object, snapshots.Object, false, shell);
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(10));
        await app.Run(limit.Token);
    }

    [Fact]
    public async Task WaitingQuestionsAreAnnouncedAndCanBeAnswered()
    {
        Mock<IAgentService> shell = Shell();

        await RunWith(shell.Object, "", "/questions", "the laser one", "/quit");

        Assert.Contains("A question of your agent waits", console.Text);
        Assert.Contains("The agent asks: Which printer?", console.Text);
        shell.Verify(s => s.Answer(7, "the laser one", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task AConversationOfTheShellCanBeGoneOnWithAndLeftAgain()
    {
        Mock<IAgentService> shell = Shell();
        shell.Setup(s => s.Questions(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        shell.Setup(s => s.Send("s1", "try again", null, null, It.IsAny<CancellationToken>())).Callback(() =>
        {
            shell.Raise(s => s.Activity += null, new AgentEvent { Session = "s1", Kind = "message", Text = "It prints now." });
            shell.Raise(s => s.Activity += null, new AgentEvent { Session = "s1", Kind = "state", Working = false });
        });

        await RunWith(shell.Object, "", "/chats", "1", "try again", "/new", "what else", "/quit");

        Assert.Contains("1. Printer", console.Text);
        Assert.DoesNotContain("Old", console.Text);
        Assert.Contains("> set up the printer", console.Text);
        Assert.Contains("It prints now.", console.Text);
        Assert.Contains("Printer > ", console.Prompts);
        Assert.Equal(["Second: what else [briefing]"], said);
    }

    [Fact]
    public async Task WithoutAServiceTheShellsConversationsAreNotOffered()
    {
        await RunWith(null, "", "/chats", "/questions", "/quit");

        Assert.Contains("This computer has no agent service.", console.Text);
        Assert.Contains("No question waits for an answer.", console.Text);
    }
}
