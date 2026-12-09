#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

public sealed class InstanceManagerGatewayTests : IDisposable
{
    public InstanceManagerGatewayTests()
    {
        variables["HOME"] = folder.Combine("home");
        variables["XDG_STATE_HOME"] = folder.Combine("state");
        variables["XDG_CACHE_HOME"] = folder.Combine("cache");
        variables["XDG_RUNTIME_DIR"] = folder.Path;
        IRuntimeFolders folders = new SystemRuntimeFolders(variables.GetValueOrDefault);
        manager.SetupGet(item => item.IsHeadless).Returns(true);
        manager.SetupGet(item => item.Instances).Returns([]);
        manager.Setup(item => item.FindAll(It.IsAny<string>())).Returns([]);
        trust.Setup(item => item.Add(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        manager.SetupGet(item => item.Trust).Returns(trust.Object);
        gateway = new InstanceManagerGateway(manager.Object, new IpcEncoder(new DiagnosticRenderer(), new JsonFormat()), new JsonFormat(), folders, new RuntimeLocations(folders, new PeerCredentials(), variables.GetValueOrDefault), null, runner.Object);
    }

    private readonly TemporaryFolder folder = new();
    private readonly Mock<IInstanceManager> manager = new();
    private readonly Mock<ITrustService> trust = new();
    private readonly Mock<ITestRunner> runner = new();
    private readonly Dictionary<string, string> variables = [];
    private readonly InstanceManagerGateway gateway;

    public void Dispose()
        => folder.Dispose();

    private Mock<IInstance> Instance(string id = "i1", string name = "Todo", InstanceStatus status = InstanceStatus.Running)
    {
        Mock<IInstance> instance = new();
        instance.SetupGet(item => item.Id).Returns(id);
        instance.SetupGet(item => item.Name).Returns(name);
        instance.SetupGet(item => item.File).Returns("/a/Todo.ctrl");
        instance.SetupGet(item => item.Status).Returns(status);
        instance.SetupGet(item => item.StartedAt).Returns(new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero));
        manager.Setup(item => item.Find(id)).Returns(instance.Object);
        manager.Setup(item => item.Find(name)).Returns(instance.Object);
        manager.Setup(item => item.FindAll(id)).Returns([instance.Object]);
        manager.Setup(item => item.FindAll(name)).Returns([instance.Object]);
        return instance;
    }

    private void StartReturns(Mock<IInstance> instance)
        => manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(instance.Object);

    private void StartFails(InstanceStartFailure failure, string message = "failed", IReadOnlyList<Diagnostic>? diagnostics = null, IInstance? existing = null)
        => manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(failure, message, diagnostics ?? []) { Existing = existing });

    [Fact]
    public async Task RunStartsAHeadlessRequestAndReturnsTheId()
    {
        Mock<IInstance> instance = Instance("i3");
        StartRequest? seen = null;
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(instance.Object);

        RunOutcome outcome = await gateway.Run(new RunRequest { File = "/a.ctrl", Arguments = ["x"], Name = "n", WorkingDirectory = "/w" });

        Assert.Equal("i3", outcome.Id);
        Assert.Null(outcome.ExitCode);
        Assert.Equal("/a.ctrl", seen!.File);
        Assert.Equal(["x"], seen.Arguments);
        Assert.Equal("n", seen.Name);
        Assert.Equal("/w", seen.WorkingDirectory);
        Assert.True(seen.Headless);
        Assert.Equal("cli", seen.StartedBy);
    }

    [Fact]
    public async Task RunWithWaitReturnsTheOutcome()
    {
        Mock<IInstance> instance = Instance();
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceOutcome { Status = InstanceStatus.Stopped, ExitCode = 4, Result = new IntegerValue(9) });
        StartReturns(instance);

        RunOutcome outcome = await gateway.Run(new RunRequest { File = "/a.ctrl", Wait = true });

        Assert.Equal(4, outcome.ExitCode);
        Assert.Equal(9, outcome.Result!.GetValue<int>());
        Assert.Null(outcome.Error);
    }

    [Fact]
    public async Task RunWithWaitReportsTheUncaughtError()
    {
        Mock<IInstance> instance = Instance();
        instance.Setup(item => item.Wait(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceOutcome { Status = InstanceStatus.Failed, ExitCode = 1, Error = new ErrorValue(BuiltinEnumerations.ErrorKind.Member("TypeError"), "bad") });
        StartReturns(instance);

        RunOutcome outcome = await gateway.Run(new RunRequest { File = "/a.ctrl", Wait = true });

        Assert.Equal(1, outcome.ExitCode);
        Assert.Equal("TypeError: bad", outcome.Error);
    }

    [Fact]
    public async Task RunWithDiagnosticsStartsNothing()
    {
        Diagnostic diagnostic = new() { Code = "E0100", Message = "x", Span = new SourceText("/a.ctrl", "a").GetSpan(0, 1) };
        StartFails(InstanceStartFailure.Diagnostics, diagnostics: [diagnostic]);

        RunOutcome outcome = await gateway.Run(new RunRequest { File = "/a.ctrl" });

        Assert.Null(outcome.Id);
        Assert.Equal("E0100", Assert.Single(outcome.Diagnostics).Code);
    }

    [Fact]
    public async Task RunDeclinedMapsTo77()
    {
        StartFails(InstanceStartFailure.ApprovalDeclined, "approval declined");

        RunOutcome outcome = await gateway.Run(new RunRequest { File = "/a.ctrl" });

        Assert.Equal("approval declined", outcome.Refusal);
        Assert.Equal(77, outcome.RefusalCode);
    }

    [Theory]
    [InlineData("NotFound")]
    [InlineData("LimitExceeded")]
    [InlineData("Failed")]
    public async Task OtherStartFailuresMapTo1(string failure)
    {
        StartFails(Enum.Parse<InstanceStartFailure>(failure), "nope");

        RunOutcome outcome = await gateway.Run(new RunRequest { File = "/a.ctrl" });

        Assert.Equal(1, outcome.RefusalCode);
        Assert.Equal("nope", outcome.Refusal);
    }

    [Fact]
    public async Task AStartFailureThatCarriesAnExistingInstanceReturnsIt()
    {
        Mock<IInstance> existing = Instance("i2");
        StartFails(InstanceStartFailure.Failed, "running", existing: existing.Object);

        RunOutcome outcome = await gateway.Run(new RunRequest { File = "/a.ctrl" });

        Assert.Equal("i2", outcome.Id);
        Assert.Null(outcome.Refusal);
    }

    [Fact]
    public async Task ListMapsInstanceFields()
    {
        Mock<IInstance> instance = Instance("i1", "Todo", InstanceStatus.Stopped);
        instance.SetupGet(item => item.Description).Returns("A list");
        instance.SetupGet(item => item.WindowCount).Returns(2);
        instance.SetupGet(item => item.ExitCode).Returns(0);
        manager.SetupGet(item => item.Instances).Returns([instance.Object]);

        IReadOnlyList<InstanceInfo> list = await gateway.List();

        InstanceInfo info = Assert.Single(list);
        Assert.Equal("i1", info.Id);
        Assert.Equal("stopped", info.Status);
        Assert.Equal("A list", info.Description);
        Assert.Equal(2, info.Windows);
        Assert.Equal(0, info.ExitCode);
        Assert.Equal("/a/Todo.ctrl", info.File);
    }

    [Fact]
    public async Task StopStopsMatchesAndReturnsIds()
    {
        Mock<IInstance> first = Instance("i1", "Todo");
        Mock<IInstance> second = Instance("i2", "Todo");
        manager.Setup(item => item.FindAll("Todo")).Returns([first.Object, second.Object]);

        IReadOnlyList<string> stopped = await gateway.Stop("Todo", false);

        Assert.Equal(["i1", "i2"], stopped);
        first.Verify(item => item.Stop(It.IsAny<CancellationToken>()), Times.Once);
        second.Verify(item => item.Stop(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task StopWithNoMatchIsNotFound()
    {
        manager.Setup(item => item.FindAll("x")).Returns([]);

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await gateway.Stop("x", false));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task StopAllStopsOnlyLiveInstances()
    {
        Mock<IInstance> live = Instance("i1");
        Mock<IInstance> dead = Instance("i2", "Old", InstanceStatus.Stopped);
        manager.SetupGet(item => item.Instances).Returns([live.Object, dead.Object]);

        IReadOnlyList<string> stopped = await gateway.Stop(null, true);

        Assert.Equal(["i1"], stopped);
        dead.Verify(item => item.Stop(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StopAllWithNoInstancesIsNotAnError()
        => Assert.Empty(await gateway.Stop(null, true));

    [Fact]
    public async Task ReloadEncodesTheReport()
    {
        Mock<IInstance> instance = Instance();
        instance.Setup(item => item.Reload(It.IsAny<CancellationToken>())).ReturnsAsync(new ReloadReport { Applied = true, EntitiesAdded = ["Foo"], StatesReset = [new ReloadReset { Name = "count", Reason = "type changed" }], Warnings = ["dropped data"] });

        JsonNode report = await gateway.Reload("i1");

        Assert.True(report["applied"]!.GetValue<bool>());
        Assert.Equal("Foo", report["entitiesAdded"]![0]!.GetValue<string>());
        Assert.Equal("count", report["statesReset"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("dropped data", report["warnings"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task ReloadOfAnUnknownInstanceIsNotFound()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await gateway.Reload("zzz"));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task EvalInAnInstanceEncodesTheValue()
    {
        Mock<IInstance> instance = Instance();
        instance.Setup(item => item.Evaluate("count + 1", It.IsAny<CancellationToken>())).ReturnsAsync(new IntegerValue(4));

        JsonNode? value = await gateway.Eval("count + 1", "i1", []);

        Assert.Equal(4, value!.GetValue<int>());
    }

    [Fact]
    public async Task EvalWithoutAnInstanceUsesAThrowawayWithNoPermissions()
    {
        Mock<IInstance> instance = Instance("i9");
        instance.Setup(item => item.Evaluate("1 + 1", It.IsAny<CancellationToken>())).ReturnsAsync(new IntegerValue(2));
        StartRequest? seen = null;
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(instance.Object);

        JsonNode? value = await gateway.Eval("1 + 1", null, []);

        Assert.Equal(2, value!.GetValue<int>());
        Assert.Empty(seen!.Allow!);
        Assert.Empty(seen.Ceiling!);
        Assert.Equal("eval", seen.StartedBy);
        instance.Verify(item => item.Stop(It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(File.Exists(seen.File));
    }

    [Fact]
    public async Task EvalWithAllowGrantsThosePermissions()
    {
        Mock<IInstance> instance = Instance("i9");
        instance.Setup(item => item.Evaluate(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(NullValue.Instance);
        StartRequest? seen = null;
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(instance.Object);

        await gateway.Eval("1", null, ["Shell", "Network"]);

        Assert.Equal(new[] { "Network", "Shell" }, seen!.Allow!.Order());
    }

    [Fact]
    public async Task ThrowawayInstanceIsStoppedAndFileRemovedWhenEvaluationFails()
    {
        Mock<IInstance> instance = Instance("i9");
        instance.Setup(item => item.Evaluate(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(ScriptException.TypeError("bad"));
        StartRequest? seen = null;
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(instance.Object);

        await Assert.ThrowsAsync<ScriptException>(async () => await gateway.Eval("x", null, []));

        instance.Verify(item => item.Stop(It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(File.Exists(seen!.File));
    }

    [Fact]
    public async Task EvalDeclinedIsAPermissionError()
    {
        StartFails(InstanceStartFailure.ApprovalDeclined, "declined");

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Eval("1", null, ["Shell"]));

        Assert.Equal("PermissionError", failure.Kind);
    }

    [Fact]
    public async Task CallInAnInstanceConvertsArguments()
    {
        Mock<IInstance> instance = Instance();
        IReadOnlyList<ScriptValue>? seen = null;
        instance.Setup(item => item.Call("Add", It.IsAny<IReadOnlyList<ScriptValue>>(), It.IsAny<CancellationToken>())).Callback<string, IReadOnlyList<ScriptValue>, CancellationToken>((_, arguments, _) => seen = arguments).ReturnsAsync(new IntegerValue(5));

        JsonNode? value = await gateway.Call("i1", "Add", [JsonValue.Create(2), JsonValue.Create("x"), JsonNode.Parse("[1]")]);

        Assert.Equal(5, value!.GetValue<int>());
        Assert.Equal(3, seen!.Count);
        Assert.IsType<IntegerValue>(seen[0]);
        Assert.IsType<StringValue>(seen[1]);
        Assert.IsType<ListValue>(seen[2]);
    }

    [Fact]
    public async Task CallOfAFileEvaluatesTheCallInAKeepAliveWrapperThatImportsIt()
    {
        string file = folder.Write("T.ctrl", "function Add(a, b)\n  a + b\n");
        Mock<IInstance> instance = Instance("i9");
        instance.Setup(item => item.Evaluate("Add(Json.Parse(\"1\"), Json.Parse(\"2\"))", It.IsAny<CancellationToken>())).ReturnsAsync(new IntegerValue(3));
        StartRequest? seen = null;
        string? wrapper = null;
        manager.Setup(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>())).Callback<StartRequest, CancellationToken>((request, _) =>
        {
            seen = request;
            wrapper = File.ReadAllText(request.File);
        }).ReturnsAsync(instance.Object);

        JsonNode? value = await gateway.Call(file, "Add", [JsonValue.Create(1), JsonValue.Create(2)]);

        Assert.Equal(3, value!.GetValue<int>());
        Assert.Contains("KeepAlive: true", wrapper);
        Assert.Contains($"import \"{file}\"", wrapper);
        Assert.Equal("call", seen!.Name);
        Assert.Null(seen.Ceiling);
        instance.Verify(item => item.Stop(It.IsAny<CancellationToken>()), Times.Once);
        Assert.False(File.Exists(seen.File));
    }

    [Fact]
    public async Task CallOfAFileWithAnInvalidFunctionNameIsInvalidParams()
    {
        string file = folder.Write("T.ctrl", "function Add(a, b)\n  a + b\n");

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Call(file, "Add(1) + Evil()", []));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
        manager.Verify(item => item.Start(It.IsAny<StartRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CallOfNothingIsNotFound()
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await gateway.Call("/nowhere.ctrl", "F", []));

        Assert.Equal("NotFoundError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task InspectReturnsTheOutline()
    {
        Mock<IInstance> instance = Instance();
        Mock<IUiInspector> ui = new();
        ui.Setup(item => item.Outline(null, null, It.IsAny<CancellationToken>())).ReturnsAsync("window Main \"T\" 300x200\n  Text");
        instance.SetupGet(item => item.Ui).Returns(ui.Object);

        string text = await gateway.Inspect("i1", null, false);

        Assert.Contains("window Main", text);
    }

    [Fact]
    public async Task InspectWithStateAppendsStatesEntitiesAndWarnings()
    {
        Mock<IInstance> instance = Instance();
        instance.Setup(item => item.Inspect(It.IsAny<CancellationToken>())).ReturnsAsync(new InstanceInspection
        {
            States = [new InstanceStateInfo { Name = "count", Value = "3" }, new InstanceStateInfo { Name = "token", Value = "abc", IsSecret = true }],
            Entities = [new InstanceEntityInfo { Kind = "Timer", Name = "Tick", IsRunning = true }],
            Warnings = ["could not restore 'items'"],
        });

        string text = await gateway.Inspect("i1", null, true);

        Assert.Contains("count = 3", text);
        Assert.Contains("token = ***", text);
        Assert.DoesNotContain("abc", text);
        Assert.Contains("timer Tick running", text);
        Assert.Contains("warning: could not restore 'items'", text);
    }

    [Fact]
    public async Task InspectOfAnInstanceWithoutWindowsButWithAWindowNameIsNotFound()
    {
        Instance();

        await Assert.ThrowsAsync<ScriptException>(async () => await gateway.Inspect("i1", "Main", false));
    }

    [Fact]
    public async Task ScreenshotWritesThePngPrivately()
    {
        Mock<IInstance> instance = Instance();
        Mock<IUiInspector> ui = new();
        ui.Setup(item => item.Screenshot(null, It.IsAny<CancellationToken>())).ReturnsAsync((ReadOnlyMemory<byte>)new byte[] { 1, 2, 3 });
        instance.SetupGet(item => item.Ui).Returns(ui.Object);
        string output = folder.Combine("out", "shot.png");

        string path = await gateway.Screenshot("i1", null, output);

        Assert.Equal(output, path);
        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(path));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    [Fact]
    public async Task ScreenshotWithoutAPathUsesTheCacheFolder()
    {
        Mock<IInstance> instance = Instance();
        Mock<IUiInspector> ui = new();
        ui.Setup(item => item.Screenshot(null, It.IsAny<CancellationToken>())).ReturnsAsync((ReadOnlyMemory<byte>)new byte[] { 9 });
        instance.SetupGet(item => item.Ui).Returns(ui.Object);

        string path = await gateway.Screenshot("i1", null, null);

        Assert.StartsWith(folder.Combine("cache", "ctrl", "screenshots"), path);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task ScreenshotWithoutWindowsIsNotFound()
    {
        Instance();

        await Assert.ThrowsAsync<ScriptException>(async () => await gateway.Screenshot("i1", null, null));
    }

    [Fact]
    public async Task InputReportsOnlyChangedLines()
    {
        Mock<IInstance> instance = Instance();
        Mock<IUiInspector> ui = new();
        Queue<string> outlines = new(["window Main\n  Text Count: 0\n  Button Add", "window Main\n  Text Count: 1\n  Button Add"]);
        ui.Setup(item => item.Outline(null, null, It.IsAny<CancellationToken>())).ReturnsAsync(() => outlines.Dequeue());
        instance.SetupGet(item => item.Ui).Returns(ui.Object);
        UiInputAction action = new() { Kind = UiInputKind.Click, Target = "AddButton" };

        IReadOnlyList<string> changed = await gateway.Input(new InputRequest { Instance = "i1", Action = action });

        Assert.Equal(["  Text Count: 1"], changed);
        ui.Verify(item => item.Input(null, action, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InputWithNoChangeReturnsNothing()
    {
        Mock<IInstance> instance = Instance();
        Mock<IUiInspector> ui = new();
        ui.Setup(item => item.Outline(null, null, It.IsAny<CancellationToken>())).ReturnsAsync("window Main");
        instance.SetupGet(item => item.Ui).Returns(ui.Object);

        IReadOnlyList<string> changed = await gateway.Input(new InputRequest { Instance = "i1", Action = new UiInputAction { Kind = UiInputKind.Hover, Target = "X" } });

        Assert.Empty(changed);
    }

    [Fact]
    public async Task ReadLogsForwardsTheCount()
    {
        Mock<IInstance> instance = Instance();
        LogEntry entry = new() { Time = DateTimeOffset.UtcNow, Instance = "i1", Level = "Print", Message = "hi" };
        instance.Setup(item => item.Logs(7, It.IsAny<CancellationToken>())).ReturnsAsync([entry]);

        IReadOnlyList<LogEntry> entries = await gateway.ReadLogs("i1", 7);

        Assert.Equal([entry], entries);
    }

    [Fact]
    public async Task ReadLogsDropsEntriesOfEarlierRunsThatShareTheInstanceId()
    {
        Mock<IInstance> instance = Instance();
        DateTimeOffset started = new(2026, 11, 21, 9, 0, 0, TimeSpan.Zero);
        LogEntry old = new() { Time = started.AddMinutes(-5), Instance = "i1", Level = "Print", Message = "old" };
        LogEntry current = new() { Time = started.AddSeconds(1), Instance = "i1", Level = "Print", Message = "now" };
        instance.Setup(item => item.Logs(10, It.IsAny<CancellationToken>())).ReturnsAsync([old, current]);

        IReadOnlyList<LogEntry> entries = await gateway.ReadLogs("i1", 10);

        Assert.Equal([current], entries);
    }

    [Fact]
    public void SubscribeLogsForwardsEntriesAndStatusChanges()
    {
        Mock<IInstance> instance = Instance();
        Action<LogEntry>? handler = null;
        Mock<IDisposable> inner = new();
        instance.Setup(item => item.SubscribeLogs(It.IsAny<Action<LogEntry>>())).Callback<Action<LogEntry>>(callback => handler = callback).Returns(inner.Object);
        List<LogEntry> logs = [];
        List<InstanceInfo> statuses = [];

        IDisposable subscription = gateway.SubscribeLogs("i1", logs.Add, statuses.Add);
        handler!(new LogEntry { Time = DateTimeOffset.UtcNow, Instance = "i1", Level = "Print", Message = "x" });
        instance.Raise(item => item.Changed += null, instance.Object);
        subscription.Dispose();
        instance.Raise(item => item.Changed += null, instance.Object);

        Assert.Single(logs);
        Assert.Single(statuses);
        inner.Verify(item => item.Dispose(), Times.Once);
    }

    [Fact]
    public async Task TrustListEncodesRecordsAndDirectories()
    {
        Mock<ITrustService> trust = new();
        trust.Setup(item => item.List()).Returns([new TrustRecord { Hash = "abc", Path = "/a.ctrl", ApprovedAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), Permissions = ["Shell"] }]);
        trust.Setup(item => item.Directories()).Returns([new TrustedDirectory { Path = "/trusted", MaximumPermissions = ["Network", "ReadFiles"] }]);
        manager.SetupGet(item => item.Trust).Returns(trust.Object);

        JsonNode result = await gateway.Trust("list", null);

        Assert.Equal("abc", result["records"]![0]!["hash"]!.GetValue<string>());
        Assert.Equal("2026-01-02T03:04:05Z", result["records"]![0]!["approvedAt"]!.GetValue<string>());
        Assert.Equal("Shell", result["records"]![0]!["permissions"]![0]!.GetValue<string>());
        Assert.Equal("/trusted", result["directories"]![0]!["path"]!.GetValue<string>());
        Assert.Equal(2, result["directories"]![0]!["maximumPermissions"]!.AsArray().Count);
    }

    [Fact]
    public async Task TrustRequestReportsApproval()
    {
        Mock<ITrustService> trust = new();
        trust.Setup(item => item.Add("/a.ctrl", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        manager.SetupGet(item => item.Trust).Returns(trust.Object);

        JsonNode result = await gateway.Trust("request", "/a.ctrl");

        Assert.True(result["requested"]!.GetValue<bool>());
        Assert.True(result["approved"]!.GetValue<bool>());
    }

    [Fact]
    public async Task TrustRequestOfAMissingFileIsNotFound()
    {
        Mock<ITrustService> trust = new();
        trust.Setup(item => item.Add(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(InstanceStartFailure.NotFound, "no such file"));
        manager.SetupGet(item => item.Trust).Returns(trust.Object);

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Trust("request", "/nope.ctrl"));

        Assert.Equal("NotFoundError", failure.Kind);
    }

    [Fact]
    public async Task TrustRemoveReportsTheCount()
    {
        Mock<ITrustService> trust = new();
        trust.Setup(item => item.Remove("abc", It.IsAny<CancellationToken>())).ReturnsAsync(2);
        manager.SetupGet(item => item.Trust).Returns(trust.Object);

        JsonNode result = await gateway.Trust("remove", "abc");

        Assert.Equal(2, result["removed"]!.GetValue<int>());
    }

    [Fact]
    public async Task TrustUnknownActionIsInvalidParams()
    {
        manager.SetupGet(item => item.Trust).Returns(new Mock<ITrustService>().Object);

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Trust("approve", "/a"));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public async Task TrustRequestWithoutAPathIsInvalidParams()
    {
        manager.SetupGet(item => item.Trust).Returns(new Mock<ITrustService>().Object);

        await Assert.ThrowsAsync<IpcException>(async () => await gateway.Trust("request", null));
    }

    [Fact]
    public async Task StopAllDelegatesToTheManager()
    {
        await gateway.StopAll();

        manager.Verify(item => item.StopAll(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TestChecksTrustAndRunsTheRunnerWithAScreenshotFolder()
    {
        TestRunRequest? seen = null;
        runner.Setup(item => item.Run(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).Callback<TestRunRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(new TestReport { File = "/a.ctrl", Results = [new TestOutcome { Name = "Adds", Passed = true }] });

        TestReport report = await gateway.Test(new TestRunRequest { File = "/a.ctrl", Filter = "Adds", Live = true });

        Assert.True(report.Passed);
        Assert.Equal("Adds", seen!.Filter);
        Assert.True(seen.Live);
        Assert.Equal("/a.ctrl", seen.File);
        Assert.StartsWith(folder.Combine("cache", "ctrl", "test-screenshots"), seen.ScreenshotDirectory);
        trust.Verify(item => item.Add("/a.ctrl", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TestKeepsAnExplicitScreenshotFolder()
    {
        TestRunRequest? seen = null;
        runner.Setup(item => item.Run(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).Callback<TestRunRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(new TestReport { File = "/a.ctrl", Results = [] });

        await gateway.Test(new TestRunRequest { File = "/a.ctrl", ScreenshotDirectory = "/shots" });

        Assert.Equal("/shots", seen!.ScreenshotDirectory);
    }

    [Fact]
    public async Task TestRefusesAFileThatIsNotApproved()
    {
        trust.Setup(item => item.Add(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Test(new TestRunRequest { File = "/a.ctrl" }));

        Assert.Equal("PermissionError", failure.Kind);
        runner.Verify(item => item.Run(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TestMapsAMissingFileToNotFound()
    {
        trust.Setup(item => item.Add(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(InstanceStartFailure.NotFound, "no such file"));

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Test(new TestRunRequest { File = "/a.ctrl" }));

        Assert.Equal("NotFoundError", failure.Kind);
    }

    [Theory]
    [InlineData("Diagnostics", "ValueError")]
    [InlineData("NotFound", "NotFoundError")]
    [InlineData("ApprovalDeclined", "PermissionError")]
    [InlineData("Failed", "ValueError")]
    public async Task TestMapsStartFailuresOfTheRunner(string start, string kind)
    {
        runner.Setup(item => item.Run(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InstanceStartException(Enum.Parse<InstanceStartFailure>(start), "broken"));

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Test(new TestRunRequest { File = "/a.ctrl" }));

        Assert.Equal(kind, failure.Kind);
        Assert.Equal("broken", failure.Message);
    }

    [Fact]
    public async Task TestMapsAFilterThatMatchesNothing()
    {
        runner.Setup(item => item.Run(It.IsAny<TestRunRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(ScriptException.NotFoundError("No test matches 'x'"));

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await gateway.Test(new TestRunRequest { File = "/a.ctrl", Filter = "x" }));

        Assert.Equal("NotFoundError", failure.Kind);
    }
}
