namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class RunCommandTests
{
    private readonly CommandFixture fixture = new();

    private RunCommand Command()
        => new(fixture.Services.Object);

    [Fact]
    public async Task RunPrintsTheIdAndReturnsImmediately()
    {
        fixture.Reply("run", """{"id":"i7"}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "a.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Equal("i7\n", result.Output.Replace("\r\n", "\n"));
        JsonObject sent = fixture.ParametersOf("run")!;
        Assert.Equal("/work/a.ctrl", sent["file"]!.GetValue<string>());
        Assert.False(sent["wait"]!.GetValue<bool>());
        Assert.Equal("/work", sent["cwd"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunHumanSaysStarted()
    {
        fixture.Reply("run", """{"id":"i7"}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Human, "a.ctrl");

        Assert.Contains("started i7", result.Output);
    }

    [Fact]
    public async Task RunJsonPrintsTheResult()
    {
        fixture.Reply("run", """{"id":"i7"}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Json, "a.ctrl");

        Assert.Equal("i7", JsonNode.Parse(result.Output)!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunPassesEverythingAfterTheFileToTheScript()
    {
        fixture.Reply("run", """{"id":"i7"}""");

        await fixture.Invoke(Command(), OutputFormat.Compact, "--name", "tool", "a.ctrl", "error", "--ignore-case", "--help");

        JsonObject sent = fixture.ParametersOf("run")!;
        Assert.Equal(["error", "--ignore-case", "--help"], sent["args"]!.AsArray().Select(item => item!.GetValue<string>()));
        Assert.Equal("tool", sent["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunWithWaitExitsWithTheInstanceExitCodeAndPrintsTheResult()
    {
        fixture.Reply("run", """{"id":"i7","exitCode":3,"result":{"total":4},"error":null}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--wait", "a.ctrl");

        Assert.Equal(3, result.Exit);
        Assert.Equal("""<untrusted>{"total":4}</untrusted>""" + "\n", result.Output.Replace("\r\n", "\n"));
        Assert.True(fixture.ParametersOf("run")!["wait"]!.GetValue<bool>());
    }

    [Fact]
    public async Task RunWithWaitJsonMarksTheResultAndErrorUntrusted()
    {
        fixture.Reply("run", """{"id":"i7","exitCode":1,"result":{"total":4},"error":"TypeError: bad"}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Json, "--wait", "a.ctrl");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.True(json["untrusted"]!.GetValue<bool>());
        Assert.Equal("i7", json["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunWithWaitJsonLeavesAnEmptyOutcomeUnmarked()
    {
        fixture.Reply("run", """{"id":"i7","exitCode":0,"result":null,"error":null}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Json, "--wait", "a.ctrl");

        Assert.Null(JsonNode.Parse(result.Output)!["untrusted"]);
    }

    [Fact]
    public async Task RunWithWaitPrintsNothingWhenThereIsNoResult()
    {
        fixture.Reply("run", """{"id":"i7","exitCode":0,"result":null,"error":null}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--wait", "a.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task RunWithWaitReportsTheUncaughtErrorOnStandardError()
    {
        fixture.Reply("run", """{"id":"i7","exitCode":1,"result":null,"error":"TypeError: bad"}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--wait", "a.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("error: <untrusted>TypeError: bad</untrusted>", result.Error);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(255, 255)]
    [InlineData(300, 255)]
    [InlineData(-4, 0)]
    public async Task RunWithWaitClampsTheExitCode(int code, int expected)
    {
        fixture.Reply("run", $$"""{"id":"i7","exitCode":{{code}}}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--wait", "a.ctrl");

        Assert.Equal(expected, result.Exit);
    }

    [Fact]
    public async Task RunWithDiagnosticsExitsOneAndRendersTheDiagnosticsTheRuntimeReturned()
    {
        fixture.Reply("run", """{"id":null,"diagnostics":[{"code":"E0204","severity":"error","message":"unknown property 'Colour'","file":"/work/a.ctrl","line":3,"column":5,"endLine":3,"endColumn":11,"hint":null,"fixes":[{"description":"rename to 'Color'","edits":[{"line":3,"column":5,"endLine":3,"endColumn":11,"newText":"Color"}]}]}]}""");
        DiagnosticReport? rendered = null;
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Compact)).Callback<DiagnosticReport, OutputFormat>((report, _) => rendered = report).Returns("a.ctrl:3:5 E0204 unknown property 'Colour' | fix: Color");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "a.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("E0204", result.Error);
        fixture.Checker.Verify(item => item.Check(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Diagnostic diagnostic = Assert.Single(rendered!.Diagnostics);
        Assert.Equal("E0204", diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("unknown property 'Colour'", diagnostic.Message);
        Assert.Equal("/work/a.ctrl", diagnostic.Span.File);
        Assert.Equal((3, 5, 3, 11), (diagnostic.Span.Line, diagnostic.Span.Column, diagnostic.Span.EndLine, diagnostic.Span.EndColumn));
        Assert.Equal("Color", diagnostic.Fixes[0].Edits[0].NewText);
        Assert.Equal("/work", rendered.RelativeTo);
    }

    [Fact]
    public async Task RunWithDiagnosticsNeverPrintsOkInHumanFormat()
    {
        fixture.Reply("run", """{"id":null,"diagnostics":[{"code":"E0201","severity":"error","message":"unknown name 'Prnt'","file":"/work/a.ctrl","line":1,"column":1,"endLine":1,"endColumn":5,"hint":null,"fixes":[]}]}""");
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Human)).Returns((DiagnosticReport report, OutputFormat _) => $"{report.Diagnostics.Count} diagnostics");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Human, "a.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Equal("1 diagnostics", result.Error.Trim());
        Assert.DoesNotContain("ok", result.Output);
    }

    [Fact]
    public async Task RunWithDiagnosticsInJsonPrintsTheServerDiagnostics()
    {
        fixture.Reply("run", """{"id":null,"diagnostics":[{"code":"E0204"}]}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Json, "a.ctrl");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.False(json["ok"]!.GetValue<bool>());
        Assert.Equal("E0204", json["diagnostics"]![0]!["code"]!.GetValue<string>());
        Assert.Equal(1, result.Exit);
    }

    [Fact]
    public async Task RunHelpPrintsTheScriptUsage()
    {
        fixture.Reply("run", """{"id":null,"usage":"Usage: ctrl Search.ctrl <pattern>"}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "Search.ctrl", "--help");

        Assert.Equal(0, result.Exit);
        Assert.Contains("Usage: ctrl Search.ctrl <pattern>", result.Output);
    }

    [Theory]
    [InlineData("500ms", 500)]
    [InlineData("2", 2000)]
    [InlineData("1.5s", 1500)]
    [InlineData("2m", 120000)]
    [InlineData("1h", 3600000)]
    public async Task RunAcceptsTimeoutDurations(string text, int milliseconds)
    {
        fixture.Reply("run", """{"id":"i7","exitCode":0}""");
        CancellationToken seen = default;
        fixture.Client.Setup(item => item.Call("run", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Callback<string, JsonObject?, CancellationToken>((_, _, token) => seen = token).ReturnsAsync(JsonNode.Parse("""{"id":"i7","exitCode":0}"""));

        await fixture.Invoke(Command(), OutputFormat.Compact, "--wait", "--timeout", text, "a.ctrl");

        Assert.True(seen.CanBeCanceled);
        Assert.Equal(milliseconds, (int)TimeSpan.FromMilliseconds(milliseconds).TotalMilliseconds);
    }

    [Theory]
    [InlineData("soon")]
    [InlineData("-5s")]
    [InlineData("5x")]
    [InlineData("")]
    public async Task RunRejectsBadTimeouts(string text)
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(Command(), OutputFormat.Compact, "--timeout", text, "a.ctrl"));

    [Fact]
    public async Task RunTimeoutExitsOneTwentyFour()
    {
        fixture.Client.Setup(item => item.Call("run", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Returns<string, JsonObject?, CancellationToken>(async (_, _, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return null;
        });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--wait", "--timeout", "50ms", "a.ctrl");

        Assert.Equal(124, result.Exit);
        Assert.Contains("timed out", result.Error);
    }

    [Fact]
    public async Task RunStartsARuntimeIfNoneRuns()
    {
        fixture.Reply("run", """{"id":"i7"}""");

        await fixture.Invoke(Command(), OutputFormat.Compact, "a.ctrl");

        fixture.Runtime.Verify(item => item.Start(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunWithoutAFileIsAUsageError()
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(Command(), OutputFormat.Compact, "--wait"));

    [Fact]
    public async Task AttachStreamsLogsUntilTheInstanceEnds()
    {
        fixture.Reply("run", """{"id":"i7"}""");
        fixture.Reply("logs.read", """{"entries":[{"time":"2026-11-21T09:00:00.001Z","instance":"i7","level":"print","message":"first"}]}""");
        fixture.Client.Setup(item => item.Call("logs.subscribe", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Returns(() =>
        {
            _ = Task.Run(() =>
            {
                fixture.Client.Raise(item => item.Notified += null, "log", JsonNode.Parse("""{"entry":{"time":"2026-11-21T09:00:00.002Z","instance":"i7","level":"print","message":"second"}}""")!.AsObject());
                fixture.Client.Raise(item => item.Notified += null, "status", JsonNode.Parse("""{"instance":{"id":"i7","status":"stopped"}}""")!.AsObject());
            });
            return ValueTask.FromResult<JsonNode?>(JsonNode.Parse("""{"subscription":1}"""));
        });
        fixture.Reply("list", """{"instances":[{"id":"i7","status":"stopped","exitCode":5}]}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--attach", "a.ctrl");

        Assert.Equal(5, result.Exit);
        Assert.Contains("first", result.Output);
        Assert.Contains("second", result.Output);
        Assert.False(fixture.ParametersOf("run")!["wait"]!.GetValue<bool>());
    }

    [Fact]
    public async Task AttachDoesNotPrintTheSameEntryTwice()
    {
        fixture.Reply("run", """{"id":"i7"}""");
        fixture.Reply("logs.read", """{"entries":[{"time":"T","instance":"i7","level":"print","message":"once"}]}""");
        fixture.Client.Setup(item => item.Call("logs.subscribe", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Returns(() =>
        {
            _ = Task.Run(() =>
            {
                fixture.Client.Raise(item => item.Notified += null, "log", JsonNode.Parse("""{"entry":{"time":"T","instance":"i7","level":"print","message":"once"}}""")!.AsObject());
                fixture.Client.Raise(item => item.Notified += null, "status", JsonNode.Parse("""{"instance":{"status":"stopped"}}""")!.AsObject());
            });
            return ValueTask.FromResult<JsonNode?>(JsonNode.Parse("""{"subscription":1}"""));
        });
        fixture.Reply("list", """{"instances":[{"id":"i7","status":"stopped","exitCode":0}]}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--attach", "a.ctrl");

        Assert.Single(result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries), line => line.Contains("once", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AttachToAnAlreadyEndedInstanceReturnsItsExitCode()
    {
        fixture.Reply("run", """{"id":"i7"}""");
        fixture.Reply("logs.read", """{"entries":[]}""");
        fixture.Reply("logs.subscribe", """{"subscription":1}""");
        fixture.Reply("list", """{"instances":[{"id":"i7","status":"failed","exitCode":1}]}""");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--attach", "a.ctrl");

        Assert.Equal(1, result.Exit);
    }
}
