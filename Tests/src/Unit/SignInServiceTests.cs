namespace Markwardt.AutoSystem.Tests;

public sealed class SignInServiceTests
{
    public SignInServiceTests()
    {
        provisioner.SetupGet(p => p.IsInstalled).Returns(true);
        browser.Setup(b => b.OpenIsolated(It.IsAny<string>())).Returns(app);
        browser.Setup(b => b.IsOpen(app)).Returns(true);
        login.SetupGet(l => l.Url).Returns("https://claude.com/authorize");
        login.SetupGet(l => l.Completion).Returns(completion.Task);
        agent.Setup(a => a.BeginLogin()).Returns(login.Object);
    }

    private readonly Mock<IBrowserProvisioner> provisioner = new();
    private readonly Mock<IBrowserLauncher> browser = new();
    private readonly Mock<ICompositorClient> compositor = new();
    private readonly Mock<IAgentProvider> agent = new();
    private readonly Mock<IAgentLogin> login = new();
    private readonly TaskCompletionSource<bool> completion = new();
    private readonly LaunchedApp app = new(7, "Sign in", "sh", 100, true);

    private ISignInSession Begin(ISignInCodeReceiver? receiver)
        => new SignInService(provisioner.Object, browser.Object, compositor.Object, () => receiver).Begin(agent.Object);

    [Fact]
    public async Task TheBrowserOpensOnceTheAddressIsKnownAndClosesWhenTheSignInEnds()
    {
        await using ISignInSession session = Begin(null);
        login.Raise(l => l.Updated += null);
        login.Raise(l => l.Updated += null);
        browser.Verify(b => b.OpenIsolated("https://claude.com/authorize"), Times.Once);
        Assert.False(session.IsAutomatic);
        Assert.Contains("close the window", session.Status, StringComparison.Ordinal);

        completion.SetResult(true);
        Assert.True(await session.Completion.WaitAsync(TimeSpan.FromSeconds(5)));
        browser.Verify(b => b.Close(app, It.IsAny<CancellationToken>()), Times.Once);
        compositor.Verify(c => c.SetMode(DesktopMode.Control, It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        Assert.Equal("Signed in.", session.Status);
    }

    [Fact]
    public async Task TheBrowserWaitsUntilItIsInstalledAndThenOpensByItself()
    {
        bool installed = false;
        provisioner.SetupGet(p => p.IsInstalled).Returns(() => installed);
        await using ISignInSession session = Begin(null);
        login.Raise(l => l.Updated += null);
        browser.Verify(b => b.OpenIsolated(It.IsAny<string>()), Times.Never);

        installed = true;
        for (int i = 0; i < 100; i++)
        {
            try
            {
                browser.Verify(b => b.OpenIsolated(It.IsAny<string>()), Times.Once);
                break;
            }
            catch (MockException)
            {
                await Task.Delay(50);
            }
        }

        browser.Verify(b => b.OpenIsolated(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task AWindowThatCannotBeStartedIsReportedInTheStatus()
    {
        browser.Setup(b => b.OpenIsolated(It.IsAny<string>())).Throws(new IOException("no display"));
        await using ISignInSession session = Begin(null);
        login.Raise(l => l.Updated += null);
        Assert.Contains("could not be opened: no display", session.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheCodeTheBrowserFoundIsGivenToTheLoginAndTheControlScreenComesBack()
    {
        TaskCompletionSource<string> code = new();
        Mock<ISignInCodeReceiver> receiver = new();
        receiver.SetupGet(r => r.Code).Returns(code.Task);
        await using ISignInSession session = Begin(receiver.Object);
        login.Raise(l => l.Updated += null);
        Assert.True(session.IsAutomatic);
        Assert.Contains("continues by itself", session.Status, StringComparison.Ordinal);

        code.SetResult("abcdefghijklmnop#qrstuvwxyz012345");
        for (int i = 0; i < 100; i++)
        {
            try
            {
                login.Verify(l => l.SubmitCode("abcdefghijklmnop#qrstuvwxyz012345"), Times.Once);
                break;
            }
            catch (MockException)
            {
                await Task.Delay(20);
            }
        }

        login.Verify(l => l.SubmitCode("abcdefghijklmnop#qrstuvwxyz012345"), Times.Once);
        compositor.Verify(c => c.SetMode(DesktopMode.Control, It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task ClosingTheWindowCancelsAndBringsTheControlScreenBack()
    {
        bool open = true;
        browser.Setup(b => b.IsOpen(app)).Returns(() => open);
        await using ISignInSession session = Begin(null);
        login.Raise(l => l.Updated += null);
        Assert.Contains("close the window", session.Status, StringComparison.Ordinal);

        open = false;
        for (int i = 0; i < 100 && !session.Status.Contains("was closed", StringComparison.Ordinal); i++)
        {
            await Task.Delay(50);
        }

        Assert.Contains("was closed", session.Status, StringComparison.Ordinal);
        compositor.Verify(c => c.SetMode(DesktopMode.Control, It.IsAny<CancellationToken>()), Times.AtLeastOnce);

        await session.OpenBrowser();
        browser.Verify(b => b.OpenIsolated(It.IsAny<string>()), Times.Exactly(2));
    }

    [Fact]
    public async Task OpeningTheBrowserAgainClosesTheOldWindowFirst()
    {
        await using ISignInSession session = Begin(null);
        login.Raise(l => l.Updated += null);
        await session.OpenBrowser();
        browser.Verify(b => b.Close(app, It.IsAny<CancellationToken>()), Times.Once);
        browser.Verify(b => b.OpenIsolated(It.IsAny<string>()), Times.Exactly(2));
    }
}
