namespace Markwardt.AutoSystem.Tests;

public sealed class AgentCommandLineTests
{
    private readonly Mock<IAgentService> service = new();
    private readonly Mock<IQuestionAsker> asker = new();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();

    private Task<int> Run(params string[] arguments)
        => new AgentCommandLine(service.Object, asker.Object, output, error).Run(arguments);

    [Fact]
    public async Task SessionsAreListedWithTheirState()
    {
        service.Setup(item => item.List(It.IsAny<CancellationToken>())).ReturnsAsync([
            new SessionSummary { Id = "a", Name = "Notes", Working = true },
            new SessionSummary { Id = "b", Name = "Old", CompletedAt = DateTimeOffset.UnixEpoch },
        ]);

        Assert.Equal(0, await Run("list"));

        Assert.Equal("a  working  Notes\nb  done     Old\n", output.ToString());
    }

    [Fact]
    public async Task ANewRequestStartsASessionAndWaitingPrintsTheReplies()
    {
        service.Setup(item => item.Create(null, It.IsAny<CancellationToken>())).ReturnsAsync("s1");
        service.Setup(item => item.Send("s1", "open notes", null, null, It.IsAny<CancellationToken>()))
            .Callback(() =>
            {
                service.Raise(item => item.QuestionsChanged += null, (IReadOnlyList<PendingQuestion>)[new PendingQuestion(4, "Which notes?", DateTimeOffset.UnixEpoch, "s1")]);
                service.Raise(item => item.Activity += null, new AgentEvent { Session = "other", Kind = "message", Text = "not this" });
                service.Raise(item => item.Activity += null, new AgentEvent { Session = "s1", Kind = "message", Text = "Opened." });
                service.Raise(item => item.Activity += null, new AgentEvent { Session = "s1", Kind = "state", Working = false });
            });

        Assert.Equal(0, await Run("new", "--wait", "open", "notes"));

        Assert.Equal("s1\nOpened.\n", output.ToString());
        Assert.Contains("auto-agent answer 4", error.ToString());
        service.Verify(item => item.Rename("s1", "open notes", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task QuestionsAreShownAndAnswered()
    {
        service.Setup(item => item.Questions(It.IsAny<CancellationToken>())).ReturnsAsync([new PendingQuestion(3, "Which one?", DateTimeOffset.UnixEpoch)]);
        service.Setup(item => item.Answer(3, "the first", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        asker.Setup(item => item.Ask("Ready now?", null, It.IsAny<CancellationToken>())).ReturnsAsync("yes");

        Assert.Equal(0, await Run("questions"));
        Assert.Equal(0, await Run("answer", "3", "the", "first"));
        Assert.Equal(1, await Run("answer", "9", "x"));
        Assert.Equal(0, await Run("ask", "Ready", "now?"));

        Assert.Equal("3. Which one?\nyes\n", output.ToString());
        Assert.Contains("There is no question 9.", error.ToString());
    }

    [Fact]
    public async Task SessionsAreStoppedCompletedAndDeleted()
    {
        service.Setup(item => item.History("s1", 200, It.IsAny<CancellationToken>())).ReturnsAsync([
            new AgentEvent { Session = "s1", Kind = "input", Text = "hi" },
            new AgentEvent { Session = "s1", Kind = "toolCall", Text = "$ ls" },
        ]);

        Assert.Equal(0, await Run("show", "s1"));
        Assert.Equal(0, await Run("send", "s1", "more"));
        Assert.Equal(0, await Run("stop", "s1"));
        Assert.Equal(0, await Run("done", "s1"));
        Assert.Equal(0, await Run("delete", "s1"));

        Assert.Equal("> hi\n  $ ls\n", output.ToString());
        service.Verify(item => item.Send("s1", "more", null, null, It.IsAny<CancellationToken>()));
        service.Verify(item => item.Interrupt("s1", It.IsAny<CancellationToken>()));
        service.Verify(item => item.Complete("s1", It.IsAny<CancellationToken>()));
        service.Verify(item => item.Delete("s1", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task FailuresAndUnknownCommandsSetTheExitCode()
    {
        service.Setup(item => item.Interrupt("x", It.IsAny<CancellationToken>())).ThrowsAsync(new AgentServiceException("The session 'x' is not open"));

        Assert.Equal(1, await Run("stop", "x"));
        Assert.Equal(2, await Run("nonsense"));
        Assert.Equal(0, await Run("--help"));

        Assert.Contains("not open", error.ToString());
        Assert.Contains("auto-agent ask", output.ToString());
    }
}
