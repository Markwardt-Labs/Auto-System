namespace Markwardt.ControlScript.Tests;

public sealed class ApprovalDialogTests
{
    private ApprovalRequest Request(IReadOnlyList<string>? declared = null)
        => new()
        {
            File = "/s/Todo.ctrl",
            Modules = [new ApprovalModule { Path = "/s/Todo.ctrl", Hash = new string('a', 64), IsTrusted = false }, new ApprovalModule { Path = "/s/Lib.ctrl", Hash = new string('b', 64), IsTrusted = true }],
            Declared = declared,
            Needed = ["Shell"],
            Requested = ["Power"],
            Reason = "The file is not trusted",
            Diff = "- old\n+ new",
        };

    private (IApprovalPrompt Prompt, Mock<IWindowHost> Host, List<PromptOptions> Prompts) Create(string? answer, string code = "4711")
    {
        Mock<IWindowHost> host = new();
        List<PromptOptions> prompts = [];
        host.Setup(candidate => candidate.Prompt(It.IsAny<PromptOptions>(), It.IsAny<CancellationToken>())).Callback<PromptOptions, CancellationToken>((options, _) => prompts.Add(options)).ReturnsAsync(answer);
        Mock<IWindowHostProvider> provider = new();
        provider.Setup(candidate => candidate.Get(false)).Returns(host.Object);
        return (new ApprovalDialog(provider.Object, () => code), host, prompts);
    }

    [Fact]
    public async Task TypingTheCodeApproves()
    {
        (IApprovalPrompt prompt, _, _) = Create("4711");
        Assert.True(await prompt.Ask(Request()));
    }

    [Theory]
    [InlineData("0000")]
    [InlineData("")]
    [InlineData("4711 4711")]
    [InlineData(null)]
    public async Task AnythingElseDeclines(string? answer)
    {
        (IApprovalPrompt prompt, _, _) = Create(answer);
        Assert.False(await prompt.Ask(Request()));
    }

    [Fact]
    public async Task SurroundingWhitespaceIsTolerated()
    {
        (IApprovalPrompt prompt, _, _) = Create("  4711\n");
        Assert.True(await prompt.Ask(Request()));
    }

    [Fact]
    public async Task TheDialogListsTheFileModulesHashesAndPermissions()
    {
        (IApprovalPrompt prompt, _, List<PromptOptions> prompts) = Create("4711");
        await prompt.Ask(Request(["Shell", "ReadFiles"]));
        string text = prompts.Single().Text;
        Assert.Contains("/s/Todo.ctrl", text);
        Assert.Contains("UNTRUSTED aaaaaaaaaaaa", text);
        Assert.Contains("trusted  bbbbbbbbbbbb", text);
        Assert.Contains("Permissions: Shell, ReadFiles", text);
        Assert.Contains("Host calls need: Shell", text);
        Assert.Contains("Extra permissions requested: Power", text);
        Assert.Contains("- old", text);
        Assert.Contains("Type 4711 to approve.", text);
    }

    [Fact]
    public async Task OmittedPermissionsAreSpelledOut()
    {
        (IApprovalPrompt prompt, _, List<PromptOptions> prompts) = Create("4711");
        await prompt.Ask(Request());
        Assert.Contains("Permissions omitted: everything", prompts.Single().Text);
    }

    [Fact]
    public async Task AReloadRequestSaysSo()
    {
        (IApprovalPrompt prompt, _, List<PromptOptions> prompts) = Create("4711");
        await prompt.Ask(Request() with { IsReload = true });
        Assert.Contains("A new version of a running script", prompts.Single().Text);
    }

    [Fact]
    public async Task EachAskUsesAFreshCode()
    {
        Mock<IWindowHost> host = new();
        List<string> texts = [];
        host.Setup(candidate => candidate.Prompt(It.IsAny<PromptOptions>(), It.IsAny<CancellationToken>())).Callback<PromptOptions, CancellationToken>((options, _) => texts.Add(options.Text)).ReturnsAsync("x");
        Mock<IWindowHostProvider> provider = new();
        provider.Setup(candidate => candidate.Get(false)).Returns(host.Object);
        int counter = 1000;
        IApprovalPrompt prompt = new ApprovalDialog(provider.Object, () => (counter++).ToString(CultureInfo.InvariantCulture));
        await prompt.Ask(Request());
        await prompt.Ask(Request());
        Assert.Contains("1000", texts[0]);
        Assert.Contains("1001", texts[1]);
    }

    [Fact]
    public async Task TheDialogAlwaysUsesTheDisplayHostNeverTheHeadlessOne()
    {
        (IApprovalPrompt prompt, _, _) = Create("4711");
        Mock<IWindowHostProvider> provider = new();
        Mock<IWindowHost> host = new();
        host.Setup(candidate => candidate.Prompt(It.IsAny<PromptOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync("4711");
        provider.Setup(candidate => candidate.Get(false)).Returns(host.Object);
        await new ApprovalDialog(provider.Object, () => "4711").Ask(Request());
        provider.Verify(candidate => candidate.Get(true), Times.Never);
        provider.Verify(candidate => candidate.Get(false), Times.Once);
    }

    [Fact]
    public async Task TheDefaultCodeIsFourDigits()
    {
        Mock<IWindowHostProvider> provider = new();
        Mock<IWindowHost> host = new();
        string? seen = null;
        host.Setup(candidate => candidate.Prompt(It.IsAny<PromptOptions>(), It.IsAny<CancellationToken>())).Callback<PromptOptions, CancellationToken>((options, _) => seen = options.Text).ReturnsAsync((string?)null);
        provider.Setup(candidate => candidate.Get(false)).Returns(host.Object);
        await new ApprovalDialog(provider.Object).Ask(Request());
        Assert.Matches(@"Type \d{4} to approve\.", seen);
    }
}
