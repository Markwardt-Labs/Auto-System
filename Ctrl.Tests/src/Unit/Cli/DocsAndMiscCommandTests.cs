namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class DocsAndMiscCommandTests
{
    private readonly CommandFixture fixture = new();

    private DocsEntry Entry(string kind, string owner, string name, string signature, string summary = "")
        => new() { Kind = kind, Owner = owner, Name = name, Signature = signature, Summary = summary };

    [Fact]
    public async Task GuidePrintsTheGuideText()
    {
        fixture.Guide.Setup(item => item.Read(It.IsAny<CancellationToken>())).ReturnsAsync("# Guide\nbody");

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "--guide");

        Assert.Equal("# Guide\nbody\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task GuideThatCannotBeFoundFails()
    {
        fixture.Guide.Setup(item => item.Read(It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "--guide");

        Assert.Equal(1, result.Exit);
        Assert.Contains("not available", result.Error);
    }

    [Fact]
    public async Task GuideJsonWrapsTheText()
    {
        fixture.Guide.Setup(item => item.Read(It.IsAny<CancellationToken>())).ReturnsAsync("g");

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Json, "--guide");

        Assert.Equal("g", JsonNode.Parse(result.Output)!["guide"]!.GetValue<string>());
    }

    [Fact]
    public async Task NamesCompactIsOnePerLine()
    {
        fixture.Docs.Setup(item => item.Names()).Returns(["Console", "Http"]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "--names");

        Assert.Equal("Console\nHttp\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task NamesHumanIsOneLine()
    {
        fixture.Docs.Setup(item => item.Names()).Returns(["Console", "Http"]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Human, "--names");

        Assert.Equal("Console Http\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task NamesJsonIsAnArray()
    {
        fixture.Docs.Setup(item => item.Names()).Returns(["Console"]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Json, "--names");

        Assert.Equal("Console", JsonNode.Parse(result.Output)!["names"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task TopicPrintsOneSignaturePerLineInCompactFormat()
    {
        fixture.Docs.Setup(item => item.Topic("Http")).Returns([Entry("function", "Http", "GetJson", "Http.GetJson(url, headers = null)", "gets and parses a Json body"), Entry("property", "Http", "Timeout", "Http.Timeout")]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "Http");

        Assert.Equal("Http.GetJson(url, headers = null): gets and parses a Json body\nHttp.Timeout\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task TopicHumanGroupsByOwner()
    {
        fixture.Docs.Setup(item => item.Topic("Http")).Returns([Entry("function", "Http", "A", "Http.A()"), Entry("function", "Http", "B", "Http.B()")]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Human, "Http");

        Assert.Single(Regex.Matches(result.Output, "^Http$", RegexOptions.Multiline));
        Assert.Contains("  Http.A()", result.Output);
    }

    [Fact]
    public async Task TopicJsonListsEntries()
    {
        fixture.Docs.Setup(item => item.Topic("Http")).Returns([Entry("function", "Http", "A", "Http.A()", "s")]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Json, "Http");

        JsonNode entry = JsonNode.Parse(result.Output)!["entries"]![0]!;
        Assert.Equal("function", entry["kind"]!.GetValue<string>());
        Assert.Equal("Http.A()", entry["signature"]!.GetValue<string>());
        Assert.Equal("s", entry["summary"]!.GetValue<string>());
    }

    [Fact]
    public async Task UnknownTopicSuggestsNames()
    {
        fixture.Docs.Setup(item => item.Topic("Htpp")).Returns([]);
        fixture.Docs.Setup(item => item.Suggest("Htpp")).Returns(["Http"]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "Htpp");

        Assert.Equal(1, result.Exit);
        Assert.Contains("no documentation for 'Htpp'; did you mean 'Http'?", result.Error);
    }

    [Fact]
    public async Task UnknownTopicWithoutSuggestions()
    {
        fixture.Docs.Setup(item => item.Topic("Zzz")).Returns([]);
        fixture.Docs.Setup(item => item.Suggest("Zzz")).Returns([]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "Zzz");

        Assert.Equal("no documentation for 'Zzz'\n", result.Error.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task NoArgumentsPrintsTheOverview()
    {
        fixture.Docs.Setup(item => item.Overview()).Returns([Entry("namespace", "", "Http", "Http", "3 functions")]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact);

        Assert.Equal("Http: 3 functions\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task SearchFindsEntries()
    {
        fixture.Docs.Setup(item => item.Search("clip")).Returns([Entry("function", "Desktop", "ClipboardGet", "Desktop.ClipboardGet()")]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "--search", "clip");

        Assert.Equal(0, result.Exit);
        Assert.Contains("Desktop.ClipboardGet()", result.Output);
    }

    [Fact]
    public async Task SearchWithNoMatchesExitsOne()
    {
        fixture.Docs.Setup(item => item.Search("zzz")).Returns([]);

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, "--search", "zzz");

        Assert.Equal(1, result.Exit);
        Assert.Contains("no matches", result.Output);
    }

    [Fact]
    public async Task ADocsFilePathPrintsTheOutlineOfTheFile()
    {
        using TemporaryFolder folder = new();
        string file = folder.Write("A.ctrl", "function Main()\n  1\n");
        OutlineResult outline = new() { File = file, Imports = [], Entries = [] };
        fixture.Outliner.Setup(item => item.Outline(file, null, It.IsAny<CancellationToken>())).ReturnsAsync(outline);
        fixture.Queries.Setup(item => item.Render(outline, OutputFormat.Compact)).Returns("function Main() 1-2");

        CliResult result = await fixture.Invoke(new DocsCommand(fixture.Services.Object), OutputFormat.Compact, file);

        Assert.Contains("function Main()", result.Output);
    }

    [Fact]
    public async Task VersionPrintsTheVersion()
    {
        CliResult result = await fixture.Invoke(new VersionCommand("1.2.3"), OutputFormat.Compact);

        Assert.Equal("1.2.3\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task VersionJsonWrapsTheVersion()
    {
        CliResult result = await fixture.Invoke(new VersionCommand("1.2.3"), OutputFormat.Json);

        Assert.Equal("1.2.3", JsonNode.Parse(result.Output)!["version"]!.GetValue<string>());
    }

    [Fact]
    public async Task HelpListsEveryCommandSorted()
    {
        ICommand[] commands = [new VersionCommand("1"), new CheckCommand(fixture.Services.Object)];
        HelpCommand help = new(() => commands, new ArgumentParser());

        CliResult result = await fixture.Invoke(help, OutputFormat.Compact);

        Assert.True(result.Output.IndexOf("check", StringComparison.Ordinal) < result.Output.IndexOf("version", StringComparison.Ordinal));
        Assert.Contains("--runtime", result.Output);
    }

    [Fact]
    public async Task HelpForACommandShowsItsUsageAndFlags()
    {
        ICommand[] commands = [new FmtCommand(fixture.Services.Object)];
        HelpCommand help = new(() => commands, new ArgumentParser());

        CliResult result = await fixture.Invoke(help, OutputFormat.Compact, "fmt");

        Assert.Contains("ctrl fmt <file>... [--check] [--stdout]", result.Output);
        Assert.Contains("--check", result.Output);
        Assert.Contains("--stdout", result.Output);
        Assert.Contains("--format <value>", result.Output);
    }

    [Fact]
    public async Task HelpForAnUnknownCommandIsAUsageError()
    {
        HelpCommand help = new(() => [], new ArgumentParser());

        CliResult result = await fixture.Invoke(help, OutputFormat.Compact, "zzz");

        Assert.Equal(64, result.Exit);
    }

    [Fact]
    public async Task DaemonRejectsInvalidRuntimeNames()
    {
        fixture.Locations.Setup(item => item.IsValidName("Bad")).Returns(false);
        DaemonCommand command = new(fixture.Services.Object, "1");

        await Assert.ThrowsAsync<UsageException>(async () => await fixture.InvokeWith(command, OutputFormat.Compact, string.Empty, "Bad", false));
    }

    [Fact]
    public async Task DaemonReportsAnAlreadyRunningRuntime()
    {
        DaemonCommand command = new(fixture.Services.Object, "1");

        CliResult result = await fixture.Invoke(command, OutputFormat.Compact);

        Assert.Equal(0, result.Exit);
        Assert.Contains("already running", result.Output);
        fixture.Connector.Verify(item => item.Connect(It.IsAny<string>(), It.IsAny<RuntimeStart>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DaemonStartsADetachedRuntimeWithTheFlags()
    {
        fixture.Runtime.Setup(item => item.Optional(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync((IIpcClient?)null);
        RuntimeStart? seen = null;
        fixture.Connector.Setup(item => item.Connect("agent", It.IsAny<RuntimeStart>(), It.IsAny<CancellationToken>())).Callback<string, RuntimeStart, CancellationToken>((_, start, _) => seen = start).ReturnsAsync(fixture.Client.Object);
        DaemonCommand command = new(fixture.Services.Object, "1");

        CliResult result = await fixture.InvokeWith(command, OutputFormat.Compact, string.Empty, "agent", false, "--headless", "--allow", "Shell,Network");

        Assert.Equal(0, result.Exit);
        Assert.Contains("started the runtime 'agent' (headless)", result.Output);
        Assert.True(seen!.Headless);
        Assert.Equal(["Shell", "Network"], seen.Allow);
    }

    [Fact]
    public async Task DaemonForegroundRunsTheDaemonUntilCancelled()
    {
        Mock<IRuntimeHostFactory> hosts = new();
        Mock<IRuntimeLocations> locations = new();
        locations.Setup(item => item.IsValidName(It.IsAny<string>())).Returns(true);
        locations.Setup(item => item.SocketPath(It.IsAny<string>())).Throws(new InvalidOperationException("no socket dir"));
        fixture.Services.SetupGet(item => item.Hosts).Returns(hosts.Object);
        fixture.Services.SetupGet(item => item.Locations).Returns(locations.Object);
        DaemonCommand command = new(fixture.Services.Object, "1");

        CliResult result = await fixture.Invoke(command, OutputFormat.Compact, "--foreground");

        Assert.Equal(69, result.Exit);
        Assert.Contains("no socket dir", result.Error);
    }

    [Fact]
    public async Task DaemonRejectsPositionals()
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(new DaemonCommand(fixture.Services.Object, "1"), OutputFormat.Compact, "extra"));
}
