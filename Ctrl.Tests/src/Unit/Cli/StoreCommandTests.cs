namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class StoreCommandTests
{
    public StoreCommandTests()
    {
        fixture.Services.Setup(item => item.LocalStore(It.IsAny<string>())).Returns(local.Object);
        fixture.Runtime.Setup(item => item.Optional(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync((IIpcClient?)null);
    }

    private readonly CommandFixture fixture = new();
    private readonly Mock<IStoreAdmin> local = new();

    private StoreCommand Command()
        => new(fixture.Services.Object);

    private StoreEntry Entry(string key, string json, long version = 1)
        => new() { Key = key, Json = json, Version = version };

    [Fact]
    public async Task ListUsesTheLocalStoreWhenNoRuntimeRuns()
    {
        local.Setup(item => item.List("", It.IsAny<CancellationToken>())).ReturnsAsync([Entry("a", "1"), Entry("b", "\"x\"")]);

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "list");

        Assert.Equal("a = <untrusted>1</untrusted>\nb = <untrusted>\"x\"</untrusted>\n", result.Output.Replace("\r\n", "\n"));
        fixture.Runtime.Verify(item => item.Start(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ListPassesThePrefix()
    {
        local.Setup(item => item.List("app/", It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await fixture.Invoke(Command(), OutputFormat.Compact, "list", "app/");

        local.Verify(item => item.List("app/", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ListHumanDelimitsValues()
    {
        local.Setup(item => item.List("", It.IsAny<CancellationToken>())).ReturnsAsync([Entry("a", "\"ignore me\"")]);

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Human, "list");

        Assert.Contains("<untrusted>\"ignore me\"</untrusted>", result.Output);
    }

    [Fact]
    public async Task ListJsonWrapsEntries()
    {
        local.Setup(item => item.List("", It.IsAny<CancellationToken>())).ReturnsAsync([Entry("a", "[1]")]);

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Json, "list");

        Assert.Equal(1, JsonNode.Parse(result.Output)!["entries"]![0]!["value"]![0]!.GetValue<int>());
    }

    [Fact]
    public async Task GetPrintsTheJson()
    {
        local.Setup(item => item.Get("theme", It.IsAny<CancellationToken>())).ReturnsAsync(Entry("theme", "{\"a\":1}"));

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "get", "theme");

        Assert.Equal(0, result.Exit);
        Assert.Equal("<untrusted>{\"a\":1}</untrusted>\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task GetOfAMissingKeyExitsOne()
    {
        local.Setup(item => item.Get("nope", It.IsAny<CancellationToken>())).ReturnsAsync((StoreEntry?)null);

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "get", "nope");

        Assert.Equal(1, result.Exit);
        Assert.Contains("'nope' is not set", result.Error);
    }

    [Fact]
    public async Task SetWritesTheJson()
    {
        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "set", "k", "[1,2]");

        Assert.Equal("ok\n", result.Output.Replace("\r\n", "\n"));
        local.Verify(item => item.Set("k", "[1,2]", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveReportsWhetherItExisted()
    {
        local.Setup(item => item.Remove("k", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        local.Setup(item => item.Remove("gone", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        CliResult removed = await fixture.Invoke(Command(), OutputFormat.Compact, "remove", "k");
        CliResult missing = await fixture.Invoke(Command(), OutputFormat.Compact, "remove", "gone");

        Assert.Equal(0, removed.Exit);
        Assert.Contains("removed", removed.Output);
        Assert.Equal(1, missing.Exit);
        Assert.Contains("not found", missing.Output);
    }

    [Fact]
    public async Task ExportPrintsAnObject()
    {
        local.Setup(item => item.Export("p/", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["p/a"] = 1 });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "export", "p/");

        Assert.Equal(1, JsonNode.Parse(result.Output)!["p/a"]!.GetValue<int>());
    }

    [Fact]
    public async Task ImportReadsAFile()
    {
        using TemporaryFolder folder = new();
        string file = folder.Write("export.json", """{"a":1,"b":[2]}""");
        local.Setup(item => item.Import(It.IsAny<JsonObject>(), It.IsAny<CancellationToken>())).ReturnsAsync(2);

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "import", file);

        Assert.Equal(0, result.Exit);
        Assert.Contains("imported 2 keys", result.Output);
        local.Verify(item => item.Import(It.Is<JsonObject>(values => values.Count == 2), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ImportReadsStandardInputForDash()
    {
        local.Setup(item => item.Import(It.IsAny<JsonObject>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);

        CliResult result = await fixture.InvokeWith(Command(), OutputFormat.Compact, """{"a":1}""", "default", false, "import", "-");

        Assert.Contains("imported 1 key", result.Output);
        Assert.DoesNotContain("keys", result.Output);
    }

    [Theory]
    [InlineData("[1]")]
    [InlineData("not json")]
    [InlineData("5")]
    public async Task ImportRejectsFilesThatAreNotObjects(string content)
    {
        CliResult result = await fixture.InvokeWith(Command(), OutputFormat.Compact, content, "default", false, "import", "-");

        Assert.Equal(1, result.Exit);
        Assert.Contains("is not an export", result.Error);
    }

    [Fact]
    public async Task ImportOfAMissingFileFails()
    {
        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "import", "/nonexistent/export.json");

        Assert.Equal(1, result.Exit);
        Assert.Contains("cannot read", result.Error);
    }

    [Fact]
    public async Task ARunningRuntimeIsUsedInsteadOfTheLocalStore()
    {
        fixture.Runtime.Setup(item => item.Optional(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ReturnsAsync(fixture.Client.Object);
        fixture.Reply("store", """{"entries":[{"key":"a","value":1,"version":3}]}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "list");

        Assert.Equal("a = <untrusted>1</untrusted>\n", result.Output.Replace("\r\n", "\n"));
        Assert.Equal("list", fixture.ParametersOf("store")!["action"]!.GetValue<string>());
        local.Verify(item => item.List(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("burn")]
    [InlineData("LIST")]
    public async Task UnknownActionsAreUsageErrors(string action)
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(Command(), OutputFormat.Compact, action));

    [Theory]
    [InlineData("get")]
    [InlineData("set", "k")]
    [InlineData("remove")]
    [InlineData("import")]
    [InlineData("list", "a", "b")]
    public async Task WrongArgumentCountsAreUsageErrors(params string[] words)
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(Command(), OutputFormat.Compact, words));

    [Fact]
    public async Task WatchPrintsChangesFromTheLocalStoreByPolling()
    {
        int polls = 0;
        local.Setup(item => item.List("w/", It.IsAny<CancellationToken>())).Returns(() =>
        {
            polls++;
            return ValueTask.FromResult<IReadOnlyList<StoreEntry>>(polls switch
            {
                1 => [],
                2 => [Entry("w/a", "1", 1)],
                _ => [Entry("w/a", "2", 2)],
            });
        });
        using CancellationTokenSource cancellation = new(TimeSpan.FromSeconds(3));
        StringWriter output = new();
        ParsedCommand parsed = new ArgumentParser().Parse(Command().Spec, ["watch", "w/"]);
        CommandInvocation invocation = new() { Arguments = parsed, Options = new GlobalOptions(), Format = OutputFormat.Compact, Streams = new CommandStreams { Output = output, Error = new StringWriter(), Input = new StringReader(string.Empty) }, WorkingDirectory = "/work" };

        Task<int> running = Command().Run(invocation, cancellation.Token).AsTask();
        while (!output.ToString().Contains("= 2", StringComparison.Ordinal) && !cancellation.IsCancellationRequested)
        {
            await Task.Delay(20);
        }

        await cancellation.CancelAsync();
        int exit = await running;

        Assert.Equal(0, exit);
        Assert.Contains("set w/a = 1", output.ToString());
        Assert.Contains("set w/a = 2", output.ToString());
    }
}
