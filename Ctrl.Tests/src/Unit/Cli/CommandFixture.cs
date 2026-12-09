namespace Markwardt.ControlScript.Tests;

internal sealed class CommandFixture
{
    public CommandFixture()
    {
        Services.SetupGet(item => item.Runtime).Returns(Runtime.Object);
        Services.SetupGet(item => item.Json).Returns(new JsonPrinter());
        Services.SetupGet(item => item.Files).Returns(new TextFiles());
        Services.SetupGet(item => item.Tooling).Returns(Tooling.Object);
        Services.SetupGet(item => item.Formatter).Returns(Formatter.Object);
        Services.SetupGet(item => item.Checker).Returns(Checker.Object);
        Services.SetupGet(item => item.Docs).Returns(Docs.Object);
        Services.SetupGet(item => item.Guide).Returns(Guide.Object);
        Services.SetupGet(item => item.Connector).Returns(Connector.Object);
        Services.SetupGet(item => item.Environment).Returns(new FakeEnvironment("/work"));
        Services.SetupGet(item => item.Locations).Returns(Locations.Object);
        Locations.Setup(item => item.IsValidName(It.IsAny<string>())).Returns(true);
        Tooling.SetupGet(item => item.Analyzer).Returns(Analyzer.Object);
        Tooling.SetupGet(item => item.Formatter).Returns(Formatter.Object);
        Tooling.SetupGet(item => item.Fixer).Returns(Fixer.Object);
        Tooling.SetupGet(item => item.Outliner).Returns(Outliner.Object);
        Tooling.SetupGet(item => item.Shower).Returns(Shower.Object);
        Tooling.SetupGet(item => item.Usages).Returns(UsageFinder.Object);
        Tooling.SetupGet(item => item.Renamer).Returns(Renamer.Object);
        Tooling.SetupGet(item => item.Editor).Returns(Editor.Object);
        Tooling.SetupGet(item => item.Diagnostics).Returns(Diagnostics.Object);
        Tooling.SetupGet(item => item.Queries).Returns(Queries.Object);
        Tooling.SetupGet(item => item.Edits).Returns(Edits.Object);
        Tooling.SetupGet(item => item.Committer).Returns(Committer.Object);
        Runtime.Setup(item => item.Start(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync(Client.Object);
        Runtime.Setup(item => item.Existing(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync(Client.Object);
        Runtime.Setup(item => item.Optional(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync(Client.Object);
        Client.Setup(item => item.Call(It.IsAny<string>(), It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Returns<string, JsonObject?, CancellationToken>((method, parameters, _) =>
        {
            Calls.Add((method, parameters));
            return ValueTask.FromResult(replies.TryGetValue(method, out Func<JsonObject?, JsonNode?>? reply) ? reply(parameters) : null);
        });
        Client.SetupGet(item => item.Closed).Returns(Task.Delay(Timeout.Infinite));
    }

    private readonly Dictionary<string, Func<JsonObject?, JsonNode?>> replies = [];

    public Mock<ICliServices> Services { get; } = new();

    public Mock<IRuntimeAccess> Runtime { get; } = new();

    public Mock<IRuntimeConnector> Connector { get; } = new();

    public Mock<IIpcClient> Client { get; } = new();

    public Mock<IToolingServices> Tooling { get; } = new();

    public Mock<IScriptChecker> Checker { get; } = new();

    public Mock<IDocsGenerator> Docs { get; } = new();

    public Mock<IGuideText> Guide { get; } = new();

    public Mock<IRuntimeLocations> Locations { get; } = new();

    public Mock<IAnalyzer> Analyzer { get; } = new();

    public Mock<IFormatter> Formatter { get; } = new();

    public Mock<IFixer> Fixer { get; } = new();

    public Mock<IOutliner> Outliner { get; } = new();

    public Mock<IShower> Shower { get; } = new();

    public Mock<IUsageFinder> UsageFinder { get; } = new();

    public Mock<IRenamer> Renamer { get; } = new();

    public Mock<IEditor> Editor { get; } = new();

    public Mock<IDiagnosticRenderer> Diagnostics { get; } = new();

    public Mock<IQueryRenderer> Queries { get; } = new();

    public Mock<ITextEdits> Edits { get; } = new();

    public Mock<IFileCommitter> Committer { get; } = new();

    public List<(string Method, JsonObject? Parameters)> Calls { get; } = [];

    public string Clock()
        => new DateTimeOffset(2026, 11, 21, 9, 14, 3, 512, TimeSpan.Zero).ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

    public void Reply(string method, string json)
        => replies[method] = _ => JsonNode.Parse(json);

    public void Reply(string method, Func<JsonObject?, JsonNode?> reply)
        => replies[method] = reply;

    public JsonObject? ParametersOf(string method)
        => Calls.Last(call => call.Method == method).Parameters;

    public async Task<CliResult> Invoke(ICommand command, OutputFormat format, params string[] arguments)
        => await InvokeWith(command, format, string.Empty, "default", false, arguments);

    public async Task<CliResult> InvokeWith(ICommand command, OutputFormat format, string input, string runtime, bool sharedStorage, params string[] arguments)
    {
        StringWriter output = new();
        StringWriter error = new();
        ParsedCommand parsed = new ArgumentParser().Parse(command.Spec, arguments);
        CommandInvocation invocation = new()
        {
            Arguments = parsed,
            Options = new GlobalOptions { Runtime = runtime, SharedStorage = sharedStorage },
            Format = format,
            Streams = new CommandStreams { Output = output, Error = error, Input = new StringReader(input) },
            WorkingDirectory = "/work",
        };
        int exit = await command.Run(invocation);
        return new CliResult(exit, output.ToString(), error.ToString());
    }
}
