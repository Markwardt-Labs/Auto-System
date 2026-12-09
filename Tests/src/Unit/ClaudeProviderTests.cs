namespace Markwardt.AutoSystem.Tests;

public sealed class ClaudeProviderTests
{
    [Fact]
    public void ParsesASignedInStatus()
    {
        AgentAuthStatus status = ClaudeProvider.ParseStatus("""{"loggedIn": true, "authMethod": "claude.ai", "subscriptionType": "max", "email": "x@y.z"}""");
        Assert.True(status.LoggedIn);
        Assert.Equal("claude.ai", status.Method);
        Assert.Equal("max", status.Plan);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"loggedIn": false}""")]
    public void AnythingElseIsNotSignedIn(string json)
        => Assert.False(ClaudeProvider.ParseStatus(json).LoggedIn);

    [Fact]
    public void LoginOutputIsCleanedAndTheUrlFound()
    {
        string raw = "\u001b[2J\u001b[1;1HVisit:\r\n\u001b]0;title\u0007\u001b[34mhttps://claude.ai/oauth/authorize?code=true&client_id=abc\u001b[0m\r\nPaste code here";
        string cleaned = PtyAgentLogin.StripEscapes(raw);
        Assert.DoesNotContain('\u001b', cleaned);
        Assert.Equal("https://claude.ai/oauth/authorize?code=true&client_id=abc", PtyAgentLogin.FindUrl(cleaned));
        Assert.Null(PtyAgentLogin.FindUrl("nothing here"));
    }

    [Fact]
    public void TheUrlEndsWhereThePromptTextBegins()
        => Assert.Equal(
            "https://claude.com/cai/oauth/authorize?code=true&state=QhYTiOH8v1K7Fys0h3aWG_VJ9rY4xiClkIc4ou2BYRA",
            PtyAgentLogin.FindUrl("https://claude.com/cai/oauth/authorize?code=true&state=QhYTiOH8v1K7Fys0h3aWG_VJ9rY4xiClkIc4ou2BYRAPaste code here"));

    [Fact]
    public void AWrappedUrlEndsWhereThePromptTextBeginsOnTheContinuationLine()
    {
        string first = "https://claude.com/cai/oauth/authorize?" + new string('a', 161);
        Assert.Equal(200, first.Length);
        Assert.Equal(first + "bbbb", PtyAgentLogin.FindUrl(first + "\nbbbbPaste code here\n"));
        Assert.Equal(first, PtyAgentLogin.FindUrl(first + "\nPaste code here\n"));
    }

    [Fact]
    public void CatalogFindsAgentsById()
    {
        ClaudeProvider claude = new(Mock.Of<IProcessRunner>());
        AgentProviders catalog = new([claude]);
        Assert.Same(claude, catalog.Find("claude"));
        Assert.Null(catalog.Find("other"));
        Assert.Null(catalog.Find(null));
    }

    [Fact]
    public async Task InstallRunsTheVendorInstallerThroughBash()
    {
        List<string[]> calls = [];
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("bash", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions?>(), It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, args, _, _) => calls.Add([.. args]))
            .ReturnsAsync(new ProcessResult(1, string.Empty, "boom"));
        Assert.False(await new ClaudeProvider(runner.Object).Install(_ => { }));
        Assert.Contains("curl -fsSL https://claude.ai/install.sh", calls.Single()[1], StringComparison.Ordinal);
    }
}
