namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class TestCommandTests
{
    private readonly CommandFixture fixture = new();

    private TestCommand Command()
        => new(fixture.Services.Object);

    private async Task<CliResult> Run(OutputFormat format, params string[] arguments)
        => await fixture.Invoke(Command(), format, arguments);

    private string Normalize(CliResult result)
        => result.Output.Replace("\r\n", "\n", StringComparison.Ordinal);

    [Fact]
    public void TheSpecNamesTheFlags()
    {
        CommandSpec spec = Command().Spec;

        Assert.Equal("test", spec.Name);
        Assert.Equal(["filter", "live", "timeout", "headless"], spec.Flags.Select(flag => flag.Name));
        Assert.Contains("--live", spec.Usage);
        Assert.Contains("--timeout", spec.Usage);
        Assert.Contains("--filter", spec.Usage);
    }

    [Fact]
    public void TheValueFlagsTakeValues()
    {
        CommandSpec spec = Command().Spec;

        Assert.True(spec.Flags.Single(flag => flag.Name == "filter").TakesValue);
        Assert.True(spec.Flags.Single(flag => flag.Name == "timeout").TakesValue);
        Assert.False(spec.Flags.Single(flag => flag.Name == "live").TakesValue);
    }

    [Fact]
    public async Task LiveIsSentWhenGiven()
    {
        fixture.Reply("test", """{"ok":true,"results":[]}""");

        await Run(OutputFormat.Compact, "a.ctrl", "--live");

        Assert.True(fixture.ParametersOf("test")!["live"]!.GetValue<bool>());
    }

    [Fact]
    public async Task LiveIsFalseByDefault()
    {
        fixture.Reply("test", """{"ok":true,"results":[]}""");

        await Run(OutputFormat.Compact, "a.ctrl");

        Assert.False(fixture.ParametersOf("test")!["live"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("500ms", 500)]
    [InlineData("30s", 30000)]
    [InlineData("30", 30000)]
    [InlineData("5m", 300000)]
    [InlineData("1h", 3600000)]
    [InlineData("1.5s", 1500)]
    public async Task TheTimeoutIsSentInMilliseconds(string text, long expected)
    {
        fixture.Reply("test", """{"ok":true,"results":[]}""");

        await Run(OutputFormat.Compact, "a.ctrl", "--timeout", text);

        Assert.Equal(expected, fixture.ParametersOf("test")!["timeoutMs"]!.GetValue<long>());
    }

    [Fact]
    public async Task WithoutATimeoutNoneIsSent()
    {
        fixture.Reply("test", """{"ok":true,"results":[]}""");

        await Run(OutputFormat.Compact, "a.ctrl");

        Assert.False(fixture.ParametersOf("test")!.ContainsKey("timeoutMs"));
    }

    [Theory]
    [InlineData("soon")]
    [InlineData("5x")]
    [InlineData("-3s")]
    public async Task ABadTimeoutIsAUsageError(string text)
    {
        UsageException failure = await Assert.ThrowsAsync<UsageException>(async () => await Run(OutputFormat.Compact, "a.ctrl", "--timeout", text));

        Assert.Contains("is not a duration", failure.Message);
    }

    [Fact]
    public async Task TheFilterIsSentOrNull()
    {
        fixture.Reply("test", """{"ok":true,"results":[]}""");

        await Run(OutputFormat.Compact, "a.ctrl");
        Assert.True(fixture.ParametersOf("test")!["filter"] is null);
        await Run(OutputFormat.Compact, "a.ctrl", "--filter", "Adds");

        Assert.Equal("Adds", fixture.ParametersOf("test")!["filter"]!.GetValue<string>());
    }

    [Fact]
    public async Task HumanPrintsPassesWithDurations()
    {
        fixture.Reply("test", """{"ok":true,"durationMs":1200,"results":[{"name":"Adds","passed":true,"durationMs":12}]}""");

        CliResult result = await Run(OutputFormat.Human, "a.ctrl");

        Assert.Equal("pass Adds (12 ms)\nok 1 test (1200 ms)\n", Normalize(result));
    }

    [Fact]
    public async Task CompactPrintsOnlyFailuresAndTheSummary()
    {
        fixture.Reply("test", """{"ok":true,"results":[{"name":"Adds","passed":true},{"name":"Subtracts","passed":true}]}""");

        CliResult result = await Run(OutputFormat.Compact, "a.ctrl");

        Assert.Equal("ok 2 tests\n", Normalize(result));
    }

    [Fact]
    public async Task ASingleTestIsNotPluralized()
    {
        fixture.Reply("test", """{"ok":true,"results":[{"name":"Adds","passed":true}]}""");

        Assert.Equal("ok 1 test\n", Normalize(await Run(OutputFormat.Compact, "a.ctrl")));
    }

    [Fact]
    public async Task ANoTestFileIsOk()
    {
        fixture.Reply("test", """{"ok":true,"results":[]}""");

        CliResult result = await Run(OutputFormat.Human, "a.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Equal("ok 0 tests\n", Normalize(result));
    }

    [Fact]
    public async Task ADurationFollowsTheNameOfAFailure()
    {
        fixture.Reply("test", """{"ok":false,"results":[{"name":"Adds","passed":false,"message":"expected 1","durationMs":7}]}""");

        CliResult result = await Run(OutputFormat.Human, "a.ctrl");

        Assert.Contains("FAIL Adds (7 ms): <untrusted>expected 1</untrusted>", result.Output);
    }

    [Theory]
    [InlineData("TypeError")]
    [InlineData("ValueError")]
    [InlineData("TimeoutError")]
    [InlineData("PermissionError")]
    [InlineData("NotFoundError")]
    [InlineData("InternalError")]
    [InlineData("UnexpectedExit")]
    public async Task TheKindPrefixesTheMessageInsideTheUntrustedTag(string kind)
    {
        fixture.Reply("test", $$"""{"ok":false,"results":[{"name":"T","passed":false,"kind":"{{kind}}","message":"m"}]}""");

        CliResult result = await Run(OutputFormat.Compact, "a.ctrl");

        Assert.Contains($"FAIL T: <untrusted>{kind}: m</untrusted>", result.Output);
    }

    [Theory]
    [InlineData("AssertionError")]
    [InlineData("UnhandledError")]
    [InlineData("StartError")]
    public async Task SelfExplanatoryKindsAreNotRepeated(string kind)
    {
        fixture.Reply("test", $$"""{"ok":false,"results":[{"name":"T","passed":false,"kind":"{{kind}}","message":"m"}]}""");

        CliResult result = await Run(OutputFormat.Compact, "a.ctrl");

        Assert.Contains("FAIL T: <untrusted>m</untrusted>", result.Output);
    }

    [Fact]
    public async Task ALocationAndAScreenshotAreShownAfterTheMessage()
    {
        fixture.Reply("test", """{"ok":false,"results":[{"name":"T","passed":false,"message":"m","location":"/a.ctrl:9","screenshot":"/tmp/one.png","screenshots":["/tmp/one.png","/tmp/two.png"]}]}""");

        CliResult result = await Run(OutputFormat.Compact, "a.ctrl");

        Assert.Equal("FAIL T: <untrusted>m</untrusted> (/a.ctrl:9) screenshot: /tmp/one.png\n  screenshot: /tmp/two.png\n1 of 1 failed\n", Normalize(result));
    }

    [Fact]
    public async Task AFailureWithoutAMessageSaysFailed()
    {
        fixture.Reply("test", """{"ok":false,"results":[{"name":"T","passed":false}]}""");

        CliResult result = await Run(OutputFormat.Compact, "a.ctrl");

        Assert.Contains("<untrusted>failed</untrusted>", result.Output);
    }

    [Fact]
    public async Task ADelimitedMessageKeepsItsLines()
    {
        fixture.Reply("test", """{"ok":false,"results":[{"name":"T","passed":false,"message":"Values are not equal\n  expected: 1\n  actual:   2"}]}""");

        CliResult result = await Run(OutputFormat.Compact, "a.ctrl");

        Assert.Contains("<untrusted>Values are not equal\n  expected: 1\n  actual:   2</untrusted>", Normalize(result));
    }

    [Fact]
    public async Task TheSummaryCountsFailures()
    {
        fixture.Reply("test", """{"ok":false,"durationMs":50,"results":[{"name":"A","passed":false,"message":"x"},{"name":"B","passed":true},{"name":"C","passed":false,"message":"y"}]}""");

        CliResult result = await Run(OutputFormat.Compact, "a.ctrl");

        Assert.EndsWith("2 of 3 failed (50 ms)\n", Normalize(result));
        Assert.Equal(1, result.Exit);
    }

    [Fact]
    public async Task JsonPrintsTheRuntimeReplyAndExitsByItsOutcome()
    {
        fixture.Reply("test", """{"file":"/a.ctrl","ok":true,"passed":1,"failed":0,"results":[{"name":"A","passed":true}]}""");

        CliResult result = await Run(OutputFormat.Json, "a.ctrl");

        Assert.Equal(0, result.Exit);
        JsonNode parsed = JsonNode.Parse(result.Output)!;
        Assert.Equal(1, parsed["passed"]!.GetValue<int>());
        Assert.DoesNotContain("<untrusted>", result.Output);
    }

    [Fact]
    public async Task JsonOfAFailureExitsOne()
    {
        fixture.Reply("test", """{"ok":false,"results":[{"name":"A","passed":false,"message":"m"}]}""");

        Assert.Equal(1, (await Run(OutputFormat.Json, "a.ctrl")).Exit);
    }

    [Fact]
    public async Task ARepliedFailureWithoutOkExitsOne()
    {
        fixture.Reply("test", """{"results":[]}""");

        Assert.Equal(1, (await Run(OutputFormat.Compact, "a.ctrl")).Exit);
    }

    [Fact]
    public async Task TheFileIsResolvedAgainstTheWorkingDirectory()
    {
        fixture.Reply("test", """{"ok":true,"results":[]}""");

        await Run(OutputFormat.Compact, "tests/a.ctrl");

        Assert.Equal("/work/tests/a.ctrl", fixture.ParametersOf("test")!["file"]!.GetValue<string>());
    }
}
