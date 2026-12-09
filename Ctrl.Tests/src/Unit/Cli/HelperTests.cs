namespace Markwardt.ControlScript.Tests;

public sealed class HelperTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    public void Dispose()
        => folder.Dispose();

    private JsonObject Entry(string level = "error", string message = "boom", string? file = "/a.ctrl")
        => new() { ["time"] = "2026-11-21T09:14:03.512Z", ["instance"] = "i7", ["level"] = level, ["message"] = message, ["kind"] = "TypeError", ["file"] = file, ["line"] = 41, ["column"] = 22 };

    private string Clock()
        => new DateTimeOffset(2026, 11, 21, 9, 14, 3, 512, TimeSpan.Zero).ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

    [Fact]
    public void LogPrinterCompactIsOneExactLine()
    {
        string line = new LogPrinter(new JsonPrinter()).Format(Entry(), OutputFormat.Compact);

        Assert.Equal($"{Clock()} error i7 <untrusted>TypeError: boom</untrusted> (/a.ctrl:41:22)", line);
    }

    [Fact]
    public void LogPrinterHumanDelimitsTheMessage()
    {
        string line = new LogPrinter(new JsonPrinter()).Format(Entry(), OutputFormat.Human);

        Assert.Contains("<untrusted>TypeError: boom</untrusted>", line);
        Assert.StartsWith($"{Clock()} error", line);
    }

    [Fact]
    public void LogPrinterJsonIsTheEntryOnOneLine()
    {
        string line = new LogPrinter(new JsonPrinter()).Format(Entry(), OutputFormat.Json);

        Assert.DoesNotContain('\n', line);
        Assert.Equal("boom", JsonNode.Parse(line)!["message"]!.GetValue<string>());
    }

    [Fact]
    public void LogPrinterOmitsTheLocationForEntriesWithoutAFile()
    {
        JsonObject entry = Entry("print", "hello", null);
        entry["kind"] = null;

        string line = new LogPrinter(new JsonPrinter()).Format(entry, OutputFormat.Compact);

        Assert.Equal($"{Clock()} print i7 <untrusted>hello</untrusted>", line);
    }

    [Fact]
    public void LogPrinterPrintsEachEntryOnce()
    {
        LogPrinter printer = new(new JsonPrinter());
        StringWriter writer = new();

        bool first = printer.PrintOnce(writer, Entry(), OutputFormat.Compact);
        bool second = printer.PrintOnce(writer, Entry(), OutputFormat.Compact);
        bool third = printer.PrintOnce(writer, Entry("print", "other"), OutputFormat.Compact);

        Assert.True(first);
        Assert.False(second);
        Assert.True(third);
        Assert.Equal(2, writer.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void LogPrinterShowsTheTimeOfDayInLocalTime()
    {
        TimeZoneInfo.ClearCachedData();
        JsonObject entry = Entry();
        entry["time"] = "2026-06-21T12:00:00.250Z";

        string line = new LogPrinter(new JsonPrinter()).Format(entry, OutputFormat.Compact);

        Assert.StartsWith(new DateTimeOffset(2026, 6, 21, 12, 0, 0, 250, TimeSpan.Zero).ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), line);
    }

    [Fact]
    public void LogPrinterKeepsTheTimestampOfAnUnparsableTime()
    {
        JsonObject entry = Entry();
        entry["time"] = "yesterday";

        Assert.StartsWith("yesterday error", new LogPrinter(new JsonPrinter()).Format(entry, OutputFormat.Compact));
    }

    [Fact]
    public void LogPrinterTellsEntriesOfTheSameMillisecondApartBySequence()
    {
        LogPrinter printer = new(new JsonPrinter());
        StringWriter writer = new();
        JsonObject first = Entry("print", "same");
        first["sequence"] = 1;
        JsonObject second = Entry("print", "same");
        second["sequence"] = 2;

        bool one = printer.PrintOnce(writer, first, OutputFormat.Compact);
        bool two = printer.PrintOnce(writer, second, OutputFormat.Compact);
        bool again = printer.PrintOnce(writer, second.DeepClone().AsObject(), OutputFormat.Compact);

        Assert.True(one);
        Assert.True(two);
        Assert.False(again);
    }

    [Fact]
    public void JsonPrinterLineHasNoNewlinesInsideAndKeepsUnicode()
    {
        JsonPrinter printer = new();

        string text = printer.Text(new JsonObject { ["a"] = "x\ny", ["b"] = "é" });

        Assert.DoesNotContain('\n', text);
        Assert.Contains("é", text);
    }

    [Fact]
    public void JsonPrinterNullIsTheWordNull()
        => Assert.Equal("null", new JsonPrinter().Text(null));

    [Fact]
    public void JsonPrinterIndentedWritesMultipleLines()
    {
        StringWriter writer = new();

        new JsonPrinter().Indented(writer, new JsonObject { ["a"] = 1, ["b"] = new JsonArray(1, 2) });

        Assert.True(writer.ToString().Split('\n').Length > 3);
    }

    [Fact]
    public void JsonPrinterLineWritesOneLine()
    {
        StringWriter writer = new();

        new JsonPrinter().Line(writer, new JsonObject { ["a"] = 1 });

        Assert.Equal("""{"a":1}""" + Environment.NewLine, writer.ToString());
    }

    [Fact]
    public async Task TextFilesStripsTheByteOrderMark()
    {
        string path = folder.Combine("bom.ctrl");
        await File.WriteAllBytesAsync(path, [.. new byte[] { 0xEF, 0xBB, 0xBF }, .. Encoding.UTF8.GetBytes("abc")]);

        Assert.Equal("abc", await new TextFiles().ReadText(path));
    }

    [Fact]
    public async Task TextFilesReturnsNullForAMissingFile()
        => Assert.Null(await new TextFiles().ReadText(folder.Combine("none")));

    [Fact]
    public async Task TextFilesReturnsNullForADirectory()
        => Assert.Null(await new TextFiles().ReadText(folder.Path));

    [Fact]
    public async Task GuideTextReadsTheEmbeddedGuide()
    {
        string? guide = await new GuideText().Read();

        Assert.NotNull(guide);
        Assert.StartsWith("# Guide", guide);
        Assert.Contains("ctrl docs --guide", guide);
    }

    [Fact]
    public void RegistryComposerDocumentationIncludesEveryLibrary()
    {
        using HostFixture host = new();

        IBuiltinRegistry registry = new RegistryComposer().Documentation(host.Services);

        Assert.Contains("Http", registry.Namespaces);
        Assert.Contains("Console", registry.Namespaces);
        Assert.Contains("FileSystem", registry.Namespaces);
        Assert.Contains("Print", registry.ProtectedNames);
        Assert.Contains("Task", registry.Namespaces);
        Assert.Contains("UserInterface", registry.Namespaces);
    }

    [Fact]
    public void RegistryComposerAnalysisHasOnlyCoreAndHostLibraries()
    {
        using HostFixture host = new();

        IBuiltinRegistry registry = new RegistryComposer().Analysis(host.Services);

        Assert.Contains("Http", registry.Namespaces);
        Assert.DoesNotContain("Task", registry.Namespaces);
        Assert.DoesNotContain("UserInterface", registry.Namespaces);
    }

    [Fact]
    public void ProcessHardeningAppliesOnLinux()
        => Assert.True(new ProcessHardening().Apply());

    [Fact]
    public void PeerCredentialsReportTheCurrentUser()
    {
        PeerCredentials credentials = new();

        Assert.Equal(credentials.CurrentUser, credentials.CurrentUser);
        Assert.True(credentials.CurrentUser >= 0);
    }

    [Fact]
    public async Task PeerCredentialsReadTheUserOfAConnectedPeer()
    {
        string path = folder.Combine("p.sock");
        using Socket listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(1);
        using Socket client = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await client.ConnectAsync(new UnixDomainSocketEndPoint(path));
        using Socket accepted = await listener.AcceptAsync();
        PeerCredentials credentials = new();

        Assert.Equal(credentials.CurrentUser, credentials.PeerUser(accepted));
        Assert.Equal(credentials.CurrentUser, credentials.PeerUser(client));
    }

    [Fact]
    public void PeerCredentialsOfAnUnconnectedSocketAreNotTheCurrentUser()
    {
        using Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

        PeerCredentials credentials = new();

        Assert.NotEqual(credentials.CurrentUser, credentials.PeerUser(socket));
    }

    [Fact]
    public void ProcessEnvironmentTreatsEmptyVariablesAsUnset()
    {
        ProcessEnvironment environment = new();
        string name = "CTRL_TEST_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(name, string.Empty);

        Assert.Null(environment.Variable(name));
        Environment.SetEnvironmentVariable(name, "x");
        Assert.Equal("x", environment.Variable(name));
        Environment.SetEnvironmentVariable(name, null);
    }

    [Fact]
    public void ExitCodesMatchTheDocumentedValues()
    {
        Assert.Equal(0, (int)ExitCode.Success);
        Assert.Equal(1, (int)ExitCode.Failure);
        Assert.Equal(64, (int)ExitCode.Usage);
        Assert.Equal(69, (int)ExitCode.Unreachable);
        Assert.Equal(77, (int)ExitCode.Declined);
        Assert.Equal(124, (int)ExitCode.Timeout);
    }

    [Fact]
    public void IpcLimitsMatchTheDocumentedValues()
    {
        IpcLimits limits = new();

        Assert.Equal(4 * 1024 * 1024, limits.MaximumMessageBytes);
        Assert.Equal(32, limits.MaximumConnections);
        Assert.Equal(1, limits.ProtocolVersion);
    }

    [Fact]
    public async Task RuntimeAccessStartsHeadlessWithoutADisplay()
    {
        Mock<ICliServices> services = new();
        Mock<IRuntimeConnector> connector = new();
        services.SetupGet(item => item.Environment).Returns(new FakeEnvironment("/w", false));
        services.SetupGet(item => item.Connector).Returns(connector.Object);
        RuntimeStart? seen = null;
        connector.Setup(item => item.Connect("agent", It.IsAny<RuntimeStart>(), It.IsAny<CancellationToken>())).Callback<string, RuntimeStart, CancellationToken>((_, start, _) => seen = start).ReturnsAsync(new Mock<IIpcClient>().Object);
        CommandFixture fixture = new();
        CommandInvocation invocation = Invocation("agent", "--allow", "Shell,Network");

        await new RuntimeAccess(services.Object).Start(invocation);

        Assert.True(seen!.Headless);
        Assert.Equal(["Shell", "Network"], seen.Allow);
        Assert.NotNull(fixture);
    }

    [Fact]
    public async Task RuntimeAccessStartsAVisibleRuntimeWithADisplay()
    {
        Mock<ICliServices> services = new();
        Mock<IRuntimeConnector> connector = new();
        services.SetupGet(item => item.Environment).Returns(new FakeEnvironment("/w", true));
        services.SetupGet(item => item.Connector).Returns(connector.Object);
        RuntimeStart? seen = null;
        connector.Setup(item => item.Connect(It.IsAny<string>(), It.IsAny<RuntimeStart>(), It.IsAny<CancellationToken>())).Callback<string, RuntimeStart, CancellationToken>((_, start, _) => seen = start).ReturnsAsync(new Mock<IIpcClient>().Object);

        await new RuntimeAccess(services.Object).Start(Invocation("default"));

        Assert.False(seen!.Headless);
    }

    [Fact]
    public async Task RuntimeAccessHeadlessFlagWinsOverADisplay()
    {
        Mock<ICliServices> services = new();
        Mock<IRuntimeConnector> connector = new();
        services.SetupGet(item => item.Environment).Returns(new FakeEnvironment("/w", true));
        services.SetupGet(item => item.Connector).Returns(connector.Object);
        RuntimeStart? seen = null;
        connector.Setup(item => item.Connect(It.IsAny<string>(), It.IsAny<RuntimeStart>(), It.IsAny<CancellationToken>())).Callback<string, RuntimeStart, CancellationToken>((_, start, _) => seen = start).ReturnsAsync(new Mock<IIpcClient>().Object);

        await new RuntimeAccess(services.Object).Start(Invocation("default", "--headless"));

        Assert.True(seen!.Headless);
    }

    [Fact]
    public async Task RuntimeAccessExistingFailsWhenNothingRuns()
    {
        Mock<ICliServices> services = new();
        Mock<IRuntimeConnector> connector = new();
        services.SetupGet(item => item.Connector).Returns(connector.Object);
        connector.Setup(item => item.TryConnect("agent", It.IsAny<CancellationToken>())).ReturnsAsync((IIpcClient?)null);

        RuntimeUnreachableException failure = await Assert.ThrowsAsync<RuntimeUnreachableException>(async () => await new RuntimeAccess(services.Object).Existing(Invocation("agent")));

        Assert.Contains("No 'agent' runtime is running", failure.Message);
    }

    [Fact]
    public async Task RuntimeAccessOptionalReturnsNullWhenNothingRuns()
    {
        Mock<ICliServices> services = new();
        Mock<IRuntimeConnector> connector = new();
        services.SetupGet(item => item.Connector).Returns(connector.Object);

        Assert.Null(await new RuntimeAccess(services.Object).Optional(Invocation("agent")));
    }

    private CommandInvocation Invocation(string runtime, params string[] flags)
    {
        CommandSpec spec = new RunCommand(new Mock<ICliServices>().Object).Spec;
        return new CommandInvocation
        {
            Arguments = new ArgumentParser().Parse(spec, [.. flags, "a.ctrl"]),
            Options = new GlobalOptions { Runtime = runtime },
            Format = OutputFormat.Compact,
            Streams = new CommandStreams { Output = new StringWriter(), Error = new StringWriter(), Input = new StringReader(string.Empty) },
            WorkingDirectory = "/w",
        };
    }
}
