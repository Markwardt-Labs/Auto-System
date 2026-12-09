namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ForegroundCommandTests
{
    public ForegroundCommandTests()
    {
        Mock<IHostServices> host = new();
        Mock<IDataStore> store = new();
        host.SetupGet(item => item.Store).Returns(store.Object);
        RuntimeHost runtime = new(manager.Object, host.Object, new Mock<IBuiltinRegistry>().Object, fixture.Tooling.Object, new Mock<IInstanceGateway>().Object, new Mock<IStoreAdmin>().Object, new Mock<IIpcEncoder>().Object);
        hosts.Setup(item => item.Create(It.IsAny<RuntimeHostOptions>())).Callback<RuntimeHostOptions>(options.Add).Returns(runtime);
        fixture.Services.SetupGet(item => item.Hosts).Returns(hosts.Object);
        fixture.Services.SetupGet(item => item.Environment).Returns(environment);
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) => requests.Add(request)).ReturnsAsync(instance.Object);
        instance.Setup(item => item.SubscribeLogs(It.IsAny<Action<LogEntry>>())).Callback<Action<LogEntry>>(callback => subscriber = callback).Returns(new Mock<IDisposable>().Object);
        instance.Setup(item => item.Logs(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(() => history);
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
    private List<LogEntry> history = [];

    private ForegroundCommand Command()
        => new(fixture.Services.Object);

    private LogEntry Entry(string level, string message, int ticks = 1, long sequence = 0)
        => new() { Time = new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero).AddMilliseconds(ticks), Sequence = sequence, Instance = "i1", Level = level, Message = message };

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
        history = [Entry("Print", "hello", 1), Entry("Warning", "careful", 2), Entry("Debug", "noise", 3), Entry("Error", "bad", 4)];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal("hello\n", result.Output.Replace("\r\n", "\n"));
        Assert.Contains("warning: careful", result.Error);
        Assert.Contains("error: bad", result.Error);
        Assert.DoesNotContain("noise", result.Error);
    }

    [Fact]
    public async Task ErrorEntriesShowKindAndLocation()
    {
        history = [new LogEntry { Time = DateTimeOffset.UtcNow, Instance = "i1", Level = "Error", Message = "Cannot read 'X'", Kind = "TypeError", File = "/a.ctrl", Line = 4, Column = 2 }];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Contains("error: TypeError: Cannot read 'X' (/a.ctrl:4:2)", result.Error);
    }

    [Fact]
    public async Task EntriesOfEarlierRunsInTheSameLogFileAreNotReplayed()
    {
        instance.SetupGet(item => item.StartedAt).Returns(new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero).AddMilliseconds(100));
        history = [Entry("Print", "old run", 1), Entry("Print", "this run", 500)];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal("this run\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task LiveEntriesAreStreamedAndNotDuplicatedByTheHistory()
    {
        history = [Entry("Print", "one", 1)];
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            subscriber!(Entry("Print", "one", 1));
            subscriber(Entry("Print", "two", 2));
            await Task.Yield();
            return new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 0 };
        });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["one", "two"], result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')));
    }

    [Fact]
    public async Task AnEntryIsPrintedOnceWhenTheHistoryAndTheLiveCopyDifferInTimeResolution()
    {
        LogEntry stored = Entry("Print", "one", 5, 100);
        history = [stored];
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).Returns(async () =>
        {
            subscriber!(stored with { Time = stored.Time.AddTicks(3456) });
            await Task.Yield();
            return new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 0 };
        });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["one"], Lines(result));
    }

    [Fact]
    public async Task IdenticalPrintsInTheSameInstantAreAllShownBecauseTheirSequencesDiffer()
    {
        history = [Entry("Print", "same", 5, 1), Entry("Print", "same", 5, 2), Entry("Print", "same", 5, 3)];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["same", "same", "same"], Lines(result));
    }

    [Fact]
    public async Task EntriesThatArriveWhileTheHistoryIsReadComeOutInSequenceOrderWithoutDuplicates()
    {
        bool first = true;
        history = [Entry("Print", "one", 1, 1), Entry("Print", "three", 3, 3)];
        instance.Setup(item => item.Logs(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            if (first)
            {
                first = false;
                subscriber!(Entry("Print", "two", 2, 2));
                subscriber(Entry("Print", "three", 3, 3));
            }

            return history;
        });

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["one", "two", "three"], Lines(result));
    }

    [Fact]
    public async Task AnEntryStampedInTheStartMillisecondIsNotDroppedByTheStartFilter()
    {
        instance.SetupGet(item => item.StartedAt).Returns(new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero).AddMilliseconds(5).AddTicks(4000));
        history = [Entry("Print", "first", 5, 1)];

        CliResult result = await fixture.Invoke(Command(), OutputFormat.Compact, "tool.ctrl");

        Assert.Equal(["first"], Lines(result));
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
        history = [new LogEntry { Time = DateTimeOffset.UtcNow, Instance = "i1", Level = "Error", Message = "boom", Kind = "TypeError" }];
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
