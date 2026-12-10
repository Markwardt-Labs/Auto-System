namespace Markwardt.AutoSystem.Tests;

public sealed class RescueWizardTests
{
    public RescueWizardTests()
    {
        provider.SetupGet(p => p.Id).Returns("claude");
        provider.SetupGet(p => p.DisplayName).Returns("Claude");
        provider.SetupGet(p => p.Vendor).Returns("Anthropic");
        provider.SetupGet(p => p.Detail).Returns("Detail.");
        provider.SetupGet(p => p.DefaultModel).Returns("two");
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        provider.Setup(p => p.HasModel(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        models.Setup(m => m.List(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync([new PromptModel { Id = "one", Name = "One" }, new PromptModel { Id = "two", Name = "Two" }]);
        models.Setup(m => m.DefaultSettings(provider.Object, It.IsAny<PromptModel>())).Returns(new Dictionary<string, string> { ["effort"] = "low" });
        credentials.Setup(c => c.IsSignedIn(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        agents.Setup(a => a.List(It.IsAny<CancellationToken>())).ReturnsAsync([new AgentEntry { Id = "a", Name = "Claude", ProviderId = "claude" }]);
    }

    private readonly FakeRescueConsole console = new();
    private readonly Mock<IAgentProvider> provider = new();
    private readonly Mock<IAgentCredentials> credentials = new();
    private readonly Mock<IAgentModels> models = new();
    private readonly Mock<IAgentStore> agents = new();
    private readonly List<string> opened = [];

    [Fact]
    public async Task AddsAnAgentWithTheDefaultModel()
    {
        Type("7", "1", "");

        AgentEntry? added = await Wizard().Add();

        Assert.Equal(("Claude 2", "claude", "two"), (added!.Name, added.ProviderId, added.ModelId));
        agents.Verify(a => a.Save(added, It.IsAny<CancellationToken>()));
        Assert.Contains("Type a number from 1 to 1.", console.Text);
    }

    [Fact]
    public async Task GivesUpOnEscape()
    {
        Type((string?)null);
        Assert.Null(await Wizard().Add());

        Type("1", null);
        Assert.Null(await Wizard().Add());
        agents.Verify(a => a.Save(It.IsAny<AgentEntry>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DownloadsAModelThatIsNotThere()
    {
        provider.Setup(p => p.HasModel("one", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        provider.Setup(p => p.PrepareModel("one", It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Callback<string, Action<string>, CancellationToken>((_, line, _) => line("@progress 40 Downloading"))
            .ReturnsAsync(false);
        Type("1", "1");

        Assert.Null(await Wizard().Add());
        Assert.Contains("40% Downloading", console.Text);
        Assert.Contains("could not be downloaded", console.Text);
    }

    [Fact]
    public async Task SaysWhenThereIsNoModel()
    {
        models.Setup(m => m.List(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Type("1");

        Assert.Null(await Wizard().Add());
        Assert.Contains("offers no model", console.Text);
    }

    [Fact]
    public async Task InstallsTheToolWhenAgreed()
    {
        provider.Setup(p => p.IsInstalled(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        provider.Setup(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>()))
            .Callback<Action<string>, CancellationToken>((line, _) => line("unpacking"))
            .ReturnsAsync(true);
        AgentWizard wizard = Wizard();

        Type("n");
        Assert.False(await wizard.Ready(provider.Object));
        Type("");
        Assert.True(await wizard.Ready(provider.Object));
        Assert.Contains("unpacking", console.Text);

        provider.Setup(p => p.Install(It.IsAny<Action<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Type("y");
        Assert.False(await wizard.Ready(provider.Object));
    }

    [Fact]
    public async Task SignsInWithAKey()
    {
        credentials.Setup(c => c.IsSignedIn(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        credentials.Setup(c => c.SaveApiKey(provider.Object, "bad", It.IsAny<CancellationToken>())).ReturnsAsync("The key did not work.");
        AgentWizard wizard = Wizard();

        Type("2", "bad");
        Assert.False(await wizard.Ready(provider.Object));
        Type("2", "good");
        Assert.True(await wizard.Ready(provider.Object));
        Type("2", "");
        Assert.False(await wizard.Ready(provider.Object));
        Type((string?)null);
        Assert.False(await wizard.Ready(provider.Object));
        Assert.Contains("The key did not work.", console.Text);
    }

    [Fact]
    public async Task SignsInWithASubscription()
    {
        FakeLogin login = new() { Url = "https://example.test/sign-in", Output = "Visit https://example.test/sign-in\n" };
        login.Submitted = code => login.Finish(code == "1234");
        provider.Setup(p => p.BeginConsoleLogin()).Returns(login);
        credentials.SetupSequence(c => c.IsSignedIn(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(false).ReturnsAsync(true);
        Type("", "", "1234");

        Assert.True(await Wizard().Ready(provider.Object));
        Assert.Equal(["https://example.test/sign-in"], opened);
        Assert.Contains("Visit https://example.test/sign-in", console.Text);
        Assert.Contains("Signed in.", console.Text);
    }

    [Fact]
    public async Task EndsTheSignInWhenTheToolFinishesByItself()
    {
        FakeLogin login = new() { Output = "Enter the code ABCD on the page.\n" };
        provider.Setup(p => p.BeginConsoleLogin()).Returns(login);
        credentials.Setup(c => c.IsSignedIn(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Type("1");

        Task<bool> ready = Wizard().Ready(provider.Object);
        await Task.Delay(200);
        login.Finish(false);

        Assert.False(await ready.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Contains("The sign-in did not work.", console.Text);
        Assert.True(login.Disposed);
    }

    [Fact]
    public async Task LeavesTheSignInOnEscape()
    {
        FakeLogin login = new() { Output = "text" };
        provider.Setup(p => p.BeginConsoleLogin()).Returns(login);
        credentials.Setup(c => c.IsSignedIn(provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        Type("1", null);
        Assert.False(await Wizard().Ready(provider.Object));

        console.Interrupting = () => true;
        Type("1");
        Assert.False(await Wizard().Ready(provider.Object));
        Assert.True(login.Disposed);
    }

    private void Type(params string?[] lines)
    {
        foreach (string? line in lines)
        {
            console.Lines.Enqueue(line);
        }
    }

    private AgentWizard Wizard()
        => new(console, new AgentProviders([provider.Object]), credentials.Object, models.Object, agents.Object, opened.Add, TimeSpan.FromMilliseconds(30));

    private sealed class FakeLogin : IAgentLogin
    {
        private readonly TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public event Action? Updated;

        public string? Url { get; set; }

        public string Output { get; set; } = "";

        public Task<bool> Completion => completion.Task;

        public Action<string> Submitted { get; set; } = _ => { };

        public bool Disposed { get; private set; }

        public void Finish(bool success)
        {
            completion.TrySetResult(success);
            Updated?.Invoke();
        }

        public void SubmitCode(string code)
            => Submitted(code);

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
