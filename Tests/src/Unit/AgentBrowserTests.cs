namespace Markwardt.AutoSystem.Tests;

public sealed class AgentBrowserTests : IDisposable
{
    public AgentBrowserTests()
        => launcher.Setup(item => item.Launch(It.IsAny<string>(), "sh", It.IsAny<IReadOnlyList<string>>()))
            .Callback<string, string, IReadOnlyList<string>>((_, _, arguments) =>
            {
                launches.Add(arguments[^1]);
                if (arguments[^1] == "restart")
                {
                    server.Restart();
                }
            })
            .Returns(new LaunchedApp(1, "Agent browser", "sh", 1, true));

    private readonly FakeBrowserServer server = new();
    private readonly Mock<IAppLauncher> launcher = new();
    private readonly List<string> launches = [];

    public void Dispose()
        => server.Dispose();

    private AgentBrowser Browser(TimeSpan? limit = null)
        => new(launcher.Object, server.Port, limit: limit);

    private int Count(string method)
        => server.Commands.Count(command => command.Method == method);

    [Fact]
    public async Task ASessionThatAnEarlierRunLeftIsGotRidOfByStartingTheBrowserAnew()
    {
        server.Active = true;
        await using AgentBrowser browser = Browser();

        Assert.Equal("tab0", await browser.Open("example.com"));
        await browser.Tabs();

        Assert.Equal(["restart"], launches);
        Assert.Equal(1, server.SessionsMade);
    }

    [Fact]
    public async Task ACallThatIsGivenUpKeepsTheSession()
    {
        await using AgentBrowser browser = Browser();
        using CancellationTokenSource interrupted = new();
        Task<string> opening = browser.Open("never.example", cancellation: interrupted.Token);
        await AgentServiceFixture.Until(() => Count("browsingContext.navigate") == 1);

        await interrupted.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => opening);

        Assert.Contains("about:tab0", await browser.Tabs());
        Assert.Equal(1, Count("session.new"));
        Assert.Empty(launches);
    }

    [Fact]
    public async Task APageThatNeverFinishesLoadingIsGivenUpAndTheNextCallWorks()
    {
        await using AgentBrowser browser = Browser(TimeSpan.FromMilliseconds(500));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => browser.Open("never.example"));

        Assert.Contains("did not finish", error.Message, StringComparison.Ordinal);
        Assert.Equal("tab0", await browser.Evaluate("1"));
        Assert.Equal(1, server.SessionsMade);
    }

    [Fact]
    public async Task TheSessionEndsWithTheProgram()
    {
        AgentBrowser browser = Browser();
        await browser.Tabs();

        await browser.DisposeAsync();

        Assert.False(server.Active);
        Assert.Equal(1, Count("session.end"));
    }

    [Fact]
    public async Task EveryCallerHasATabOfItsOwn()
    {
        await using AgentBrowser browser = Browser();

        Assert.Equal("tab0", await browser.Open("one.example", owner: "a"));
        Assert.Equal("tab1", await browser.Open("two.example", owner: "b"));
        Assert.Equal("tab0", await browser.Evaluate("1", owner: "a"));
        Assert.Equal("tab1", await browser.Evaluate("1", owner: "b"));
        Assert.Contains("about:tab1 (current)", await browser.Tabs("b"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => browser.Evaluate("1", owner: "c"));
        Assert.Equal("tab0", await browser.Evaluate("1", 1, "c"));
    }

    [Fact]
    public async Task ReadingRemovesTheNumbersOfAnEarlierReading()
    {
        await using AgentBrowser browser = Browser();

        await browser.Read(owner: "a");

        string script = server.Commands.Single(command => command.Method == "script.evaluate").Parameters["expression"]!.GetValue<string>();
        Assert.InRange(script.IndexOf("removeAttribute('data-agent-ref')", StringComparison.Ordinal), 0, script.IndexOf("setAttribute", StringComparison.Ordinal));
    }
}
