namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ForegroundCommandTests
{
    public ForegroundCommandTests()
    {
        Mock<IHostServices> host = new();
        Mock<IDataStore> store = new();
        host.SetupGet(item => item.Store).Returns(store.Object);
        Mock<ILogSink> log = new();
        log.Setup(item => item.Subscribe(It.IsAny<Action<LogEntry>>())).Callback<Action<LogEntry>>(callback => subscriber = callback).Returns(new Mock<IDisposable>().Object);
        host.SetupGet(item => item.Log).Returns(log.Object);
        RuntimeHost runtime = new(manager.Object, host.Object, new Mock<IBuiltinRegistry>().Object, fixture.Tooling.Object, new Mock<IInstanceGateway>().Object, new Mock<IStoreAdmin>().Object, new Mock<IIpcEncoder>().Object);
        hosts.Setup(item => item.Create(It.IsAny<RuntimeHostOptions>())).Callback<RuntimeHostOptions>(options.Add).Returns(runtime);
        fixture.Services.SetupGet(item => item.Hosts).Returns(hosts.Object);
        fixture.Services.SetupGet(item => item.Environment).Returns(environment);
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) =>
        {
            requests.Add(request);
            foreach (LogEntry entry in logged)
            {
                subscriber!(entry);
            }
        }).ReturnsAsync(instance.Object);
        instance.SetupGet(item => item.Id).Returns("i1");
        instance.Setup(item => item.Logs(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 0 });
    }

    private readonly CommandFixture fixture = new();
    private readonly Mock<IInstanceManager> manager = new();
    private readonly Mock<IInstance> instance = new();
    private readonly Mock<IRuntimeHostFactory> hosts = new();
    private readonly List<StartRequest> requests = [];
    private readonly List<RuntimeHostOptions> options = [];
    private readonly FakeEnvironment environment = new("/work");
    private Action<LogEntry>? subscriber;
    private List<LogEntry> logged = [];

    private ForegroundCommand Command()
        => new(fixture.Services.Object);

    private LogEntry Entry(string level, string message, string source = "i1")
        => new() { Time = DateTimeOffset.UtcNow, Instance = source, Level = level, Message = message };

    private void Notify(string stream, string text)
        => fixture.Client.Raise(item => item.Notified += null, "output", new JsonObject { ["stream"] = stream, ["text"] = text });

    private string[] Lines(CliResult result)
        => [.. result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r'))];

    [Fact]
    public async Task RunsTheFileWithTheArgumentsAfterIt()
    {
        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl", "error", "--ignore-case");

        Assert.Equal(0, result.Exit);
        Assert.Equal("/work/tool.ctrl", requests[0].File);
        Assert.Equal(["error", "--ignore-case"], requests[0].Arguments);
        Assert.Equal("cli", requests[0].StartedBy);
        Assert.Equal("/work", requests[0].WorkingDirectory);
    }

    [Fact]
    public async Task ConnectsTheTerminalToTheConsole()
    {
        await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.True(requests[0].Console!.IsAttached);
    }

    [Fact]
    public async Task TheConsoleReadsTheInputOfTheCommandWhenTheScriptDoes()
    {
        await fixture.InvokeWith(Command(), OutputFormat.Compact, "one\ntwo\n", "default", false, "tool.ctrl");
        IConsole console = requests[0].Console!;

        Assert.Equal("one", await console.ReadLine());
        Assert.Equal("two\n", await console.ReadAll());
    }

    [Fact]
    public async Task ExitsWithTheInstanceExitCode()
    {
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 42 });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(42, result.Exit);
    }

    [Fact]
    public async Task ClampsTheExitCodeToAByte()
    {
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 1000 });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(255, result.Exit);
    }

    [Fact]
    public async Task PrintGoesToStandardOutputAndOtherLevelsToStandardError()
    {
        logged = [Entry("Print", "hello"), Entry("Warning", "careful"), Entry("Debug", "noise"), Entry("Error", "bad")];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal("hello\n", result.Output.Replace("\r\n", "\n"));
        Assert.Contains("warning: careful", result.Error);
        Assert.Contains("error: bad", result.Error);
        Assert.DoesNotContain("noise", result.Error);
    }

    [Fact]
    public async Task ErrorEntriesShowKindAndLocation()
    {
        logged = [new LogEntry { Time = DateTimeOffset.UtcNow, Instance = "i1", Level = "Error", Message = "Cannot read 'X'", Kind = "TypeError", File = "/a.ctrl", Line = 4, Column = 2 }];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Contains("error: TypeError: Cannot read 'X' (/a.ctrl:4:2)", result.Error);
    }

    [Fact]
    public async Task EntriesLoggedWhileTheInstanceRunsFollowThoseOfItsStart()
    {
        logged = [Entry("Print", "one")];
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            subscriber!(Entry("Print", "two"));
            await Task.Yield();
            return new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 0 };
        });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["one", "two"], Lines(result));
    }

    [Fact]
    public async Task WhatIsLoggedWhileTheInstanceStartsIsShownAtOnce()
    {
        StringWriter output = new();
        string shown = string.Empty;
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) =>
        {
            request.Beginning!("i1");
            subscriber!(Entry("Print", "name?"));
            shown = output.ToString();
        }).ReturnsAsync(instance.Object);
        ParsedCommand parsed = new ArgumentParser().Parse(Command().Spec, ["tool.ctrl"]);
        CommandInvocation invocation = new() { Arguments = parsed, Options = new GlobalOptions(), Format = OutputFormat.Compact, Streams = new CommandStreams { Output = output, Error = new StringWriter(), Input = new StringReader(string.Empty) }, WorkingDirectory = "/work" };

        await Command().Run(invocation);

        Assert.Equal("name?" + Environment.NewLine, shown);
        Assert.Equal(shown, output.ToString());
    }

    [Fact]
    public async Task EntriesOfOtherInstancesAreNotShown()
    {
        logged = [Entry("Print", "other", "i2"), Entry("Print", "mine")];
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            subscriber!(Entry("Print", "other again", "i2"));
            await Task.Yield();
            return new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 0 };
        });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["mine"], Lines(result));
    }

    [Fact]
    public async Task IdenticalPrintsAreAllShown()
    {
        logged = [Entry("Print", "same"), Entry("Print", "same")];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["same", "same"], Lines(result));
    }

    [Fact]
    public async Task WithDaemonTheRuntimeRunsTheFileAndItsOutputAndExitCodeAreRelayed()
    {
        fixture.Reply("exec", _ =>
        {
            Notify("out", "hello\n");
            Notify("error", "careful\n");
            return new JsonObject { ["exitCode"] = 3 };
        });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--daemon", "tool.ctrl", "a", "--b");

        Assert.Equal(3, result.Exit);
        Assert.Equal("hello\n", result.Output);
        Assert.Equal("careful\n", result.Error);
        JsonObject sent = fixture.ParametersOf("exec")!;
        Assert.Equal("/work/tool.ctrl", sent["file"]!.GetValue<string>());
        Assert.Equal(["a", "--b"], sent["args"]!.AsArray().Select(item => item!.GetValue<string>()));
        Assert.Equal("/work", sent["cwd"]!.GetValue<string>());
        Assert.Empty(requests);
        Assert.Empty(options);
    }

    [Fact]
    public async Task WithDaemonARuntimeThatCannotBeReachedMeansTheFileRunsHere()
    {
        fixture.Runtime.Setup(item => item.Start(It.IsAny<CommandInvocation>(), It.IsAny<CancellationToken>())).ThrowsAsync(new RuntimeUnreachableException("no"));

        await fixture.Invoke(Command(), OutputFormat.Compact, "--daemon", "tool.ctrl");

        Assert.Single(requests);
    }

    [Fact]
    public async Task WithDaemonARuntimeWithoutTheMethodMeansTheFileRunsHere()
    {
        fixture.Reply("exec", _ => throw new IpcException(IpcErrorCode.MethodNotFound, "no such method"));

        await fixture.Invoke(Command(), OutputFormat.Compact, "--daemon", "tool.ctrl");

        Assert.Single(requests);
    }

    [Fact]
    public async Task WithDaemonARuntimeThatTakesNoInputMeansTheFileRunsHere()
    {
        fixture.Reply("exec.input", _ => throw new IpcException(IpcErrorCode.MethodNotFound, "no such method"));

        await fixture.Invoke(Command(), OutputFormat.Compact, "--daemon", "tool.ctrl");

        Assert.Single(requests);
        Assert.DoesNotContain(fixture.Calls, call => call.Method == "exec");
    }

    [Fact]
    public async Task WithDaemonEachRequestForInputIsAnsweredWithTheNextPiece()
    {
        using BlockingCollection<JsonObject> answers = [];
        fixture.Reply("exec.input", parameters =>
        {
            if (parameters is not null)
            {
                answers.Add((JsonObject)parameters.DeepClone());
            }

            return "ok";
        });
        List<(string Text, bool End)> received = [];
        fixture.Reply("exec", _ =>
        {
            for (int request = 0; request < 3; request++)
            {
                fixture.Client.Raise(item => item.Notified += null, "exec.read", new JsonObject());
                Assert.True(answers.TryTake(out JsonObject? answer, TimeSpan.FromSeconds(20)));
                received.Add((answer["text"]!.GetValue<string>(), answer["end"]!.GetValue<bool>()));
            }

            return new JsonObject { ["exitCode"] = 0 };
        });

        await fixture.InvokeWith(Command(), OutputFormat.Compact, "one\ntwo\n", "default", false, "--daemon", "tool.ctrl");

        Assert.Equal([("one\n", false), ("two\n", false), (string.Empty, true)], received);
        Assert.True(fixture.ParametersOf("exec")!["input"]!.GetValue<bool>());
    }

    [Fact]
    public async Task WithDaemonInputThatIsNotAskedForIsNotRead()
    {
        fixture.Reply("exec", _ => new JsonObject { ["exitCode"] = 0 });
        StringReader input = new("kept\n");
        ParsedCommand parsed = new ArgumentParser().Parse(Command().Spec, ["--daemon", "tool.ctrl"]);
        CommandInvocation invocation = new() { Arguments = parsed, Options = new GlobalOptions(), Format = OutputFormat.Compact, Streams = new CommandStreams { Output = new StringWriter(), Error = new StringWriter(), Input = input }, WorkingDirectory = "/work" };

        await Command().Run(invocation);

        Assert.Equal("kept", input.ReadLine());
        Assert.Null(Assert.Single(fixture.Calls, call => call.Method == "exec.input").Parameters);
    }

    [Fact]
    public async Task WithDaemonALostConnectionIsReportedAndTheFileIsNotRunAgain()
    {
        fixture.Reply("exec", _ => throw new IpcException(IpcErrorCode.InternalError, "gone") { Transport = true });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "--daemon", "tool.ctrl");

        Assert.Equal((int)ExitCode.Unreachable, result.Exit);
        Assert.Contains("gone", result.Error);
        Assert.Empty(requests);
    }

    [Fact]
    public async Task AnUncaughtErrorIsPrintedOnceWhenItWasNotLogged()
    {
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceOutcome { Status = InstanceStatus.Failed, ExitCode = 1, Error = new ErrorValue(BuiltinEnumerations.ErrorKind.Member("TypeError"), "boom") });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("TypeError: boom", result.Error);
    }

    [Fact]
    public async Task AnUncaughtErrorAlreadyLoggedIsNotPrintedAgain()
    {
        logged = [new LogEntry { Time = DateTimeOffset.UtcNow, Instance = "i1", Level = "Error", Message = "boom", Kind = "TypeError" }];
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceOutcome { Status = InstanceStatus.Failed, ExitCode = 1, Error = new ErrorValue(BuiltinEnumerations.ErrorKind.Member("TypeError"), "boom") });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Single(result.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task IsHeadlessWithoutADisplay()
    {
        await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.True(options[0].Headless);
        Assert.True(requests[0].Headless);
    }

    [Fact]
    public async Task IsNotHeadlessWithADisplay()
    {
        fixture.Services.SetupGet(item => item.Environment).Returns(new FakeEnvironment("/work", true));

        await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.False(options[0].Headless);
    }

    [Fact]
    public async Task HeadlessFlagForcesHeadlessWithADisplay()
    {
        fixture.Services.SetupGet(item => item.Environment).Returns(new FakeEnvironment("/work", true));

        await fixture.Invoke(Command(), OutputFormat.Compact, "--headless", "tool.ctrl");

        Assert.True(options[0].Headless);
    }

    [Fact]
    public async Task AllowIsPassedToTheRuntime()
    {
        await fixture.Invoke(Command(), OutputFormat.Compact, "--allow", "Shell,Network", "tool.ctrl");

        Assert.Equal(["Shell", "Network"], options[0].Allow);
    }

    [Fact]
    public async Task UsesTheNamedRuntime()
    {
        await fixture.InvokeWith(Command(), OutputFormat.Compact, string.Empty, "agent", false, "tool.ctrl");

        Assert.Equal("agent", options[0].RuntimeName);
    }

    [Fact]
    public async Task DiagnosticsExitOneAndAreRendered()
    {
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(InstanceStartFailure.Diagnostics, "errors", []));
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Compact)).Returns("tool.ctrl:1:1 E0100 syntax");

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("E0100", result.Error);
    }

    [Fact]
    public async Task DeclinedApprovalExitsSeventySeven()
    {
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(InstanceStartFailure.ApprovalDeclined, "approval declined"));

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(77, result.Exit);
        Assert.Contains("approval declined", result.Error);
    }

    [Theory]
    [InlineData("NotFound")]
    [InlineData("LimitExceeded")]
    [InlineData("Failed")]
    public async Task OtherStartFailuresExitOne(string failure)
    {
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(Enum.Parse<InstanceStartFailure>(failure), "nope"));

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("nope", result.Error);
    }

    [Fact]
    public async Task TheRuntimeIsStoppedWhenTheCommandEnds()
    {
        await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        manager.Verify(item => item.StopAll(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheEndedInstanceIsForgotten()
    {
        await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        manager.Verify(item => item.Forget(instance.Object), Times.Once);
    }

    [Fact]
    public async Task WithoutAFileItIsAUsageError()
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(Command(), OutputFormat.Compact));

    [Fact]
    public async Task CancellationStopsTheInstanceCleanly()
    {
        TaskCompletionSource started = new();
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).Returns(async (CancellationToken token) =>
        {
            started.TrySetResult();
            if (token.CanBeCanceled && !token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
            }

            return new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 0 };
        });
        using CancellationTokenSource cancellation = new();
        ParsedCommand parsed = new ArgumentParser().Parse(Command().Spec, ["tool.ctrl"]);
        CommandInvocation invocation = new() { Arguments = parsed, Options = new GlobalOptions(), Format = OutputFormat.Compact, Streams = new CommandStreams { Output = new StringWriter(), Error = new StringWriter(), Input = new StringReader(string.Empty) }, WorkingDirectory = "/work" };

        Task<int> running = Command().Run(invocation, cancellation.Token).AsTask();
        await started.Task;
        await cancellation.CancelAsync();

        int exit = await running.WaitAsync(TimeSpan.FromSeconds(10));
        instance.Verify(item => item.Stop(It.IsAny<CancellationToken>()), Times.Once);
        Assert.InRange(exit, 0, 255);
    }
}
