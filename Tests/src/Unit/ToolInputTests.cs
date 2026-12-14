namespace Markwardt.AutoSystem.Tests;

/// <summary>What the agent may leave out of a call to a tool.</summary>
public sealed class ToolInputTests
{
    [Fact]
    public void OnlyWhatAToolCannotDoWithoutIsRequired()
    {
        IReadOnlyList<PromptTool> tools =
        [
            .. new BrowserTools(new Mock<IAgentBrowser>().Object).Create("s1"),
            .. new StandingTools(new Mock<IStandingRequests>().Object).Create("s1"),
            .. new AppTools(new Mock<IAppLauncher>().Object).Create(),
        ];

        Dictionary<string, string> required = tools.ToDictionary(tool => tool.Name, tool => tool.InputSchema.TryGetProperty("required", out JsonElement names) ? string.Join(' ', names.EnumerateArray().Select(name => name.GetString())) : string.Empty);

        Assert.Equal("action", required["browser"]);
        Assert.Equal("action", required["standing_requests"]);
        Assert.Equal("name command", required["launch_app"]);
    }

    [Fact]
    public async Task ACallWithOnlyWhatItNeedsIsCarriedOut()
    {
        Mock<IAgentBrowser> browser = new();
        browser.Setup(b => b.Tabs("s1", It.IsAny<CancellationToken>())).ReturnsAsync("1. about:blank");

        PromptTool tool = new BrowserTools(browser.Object).Create("s1").Single();
        await tool.Handler(JsonDocument.Parse("""{"action":"tabs"}""").RootElement, default);

        browser.Verify(b => b.Tabs("s1", It.IsAny<CancellationToken>()));
    }
}
