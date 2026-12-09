#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

public sealed class IpcRoundTripTests
{
    private InstanceInfo Info(string id = "i1", string status = "running")
        => new() { Id = id, Name = "Todo", File = "/a/Todo.ctrl", Description = "d", Status = status, StartedAt = new DateTimeOffset(2026, 11, 21, 9, 14, 3, TimeSpan.Zero), Windows = 2 };

    [Fact]
    public async Task HelloReportsVersionAndRuntime()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("hello", new JsonObject { ["protocol"] = 1 });

        Assert.Equal(1, result!["protocol"]!.GetValue<int>());
        Assert.Equal("9.9.9", result["runtimeVersion"]!.GetValue<string>());
        Assert.Equal("test", result["runtime"]!.GetValue<string>());
        Assert.True(result["headless"]!.GetValue<bool>());
    }

    [Fact]
    public async Task HelloWithAnotherProtocolNamesBothVersions()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("hello", new JsonObject { ["protocol"] = 2 }));

        Assert.Contains("version 2", failure.Message);
        Assert.Contains("version 1", failure.Message);
    }

    [Fact]
    public async Task HelloWithoutProtocolFails()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        await Assert.ThrowsAsync<IpcException>(async () => await client.Call("hello"));
    }

    [Fact]
    public async Task ListReturnsInstances()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.List(It.IsAny<CancellationToken>())).ReturnsAsync([Info("i1"), Info("i2", "stopped")]);
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("list");

        JsonArray instances = result!["instances"]!.AsArray();
        Assert.Equal(2, instances.Count);
        Assert.Equal("i2", instances[1]!["id"]!.GetValue<string>());
        Assert.Equal("stopped", instances[1]!["status"]!.GetValue<string>());
        Assert.Equal("2026-11-21T09:14:03.000Z", instances[0]!["startedAt"]!.GetValue<string>());
    }

    [Fact]
    public async Task UnknownMethodIsMethodNotFoundWithAnErrorKind()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("nope"));

        Assert.Equal(IpcErrorCode.MethodNotFound, failure.Code);
        Assert.Equal("UnsupportedError", failure.Kind);
    }

    [Fact]
    public async Task ErrorKindsAreLanguageErrorKinds()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Stop("x", false, It.IsAny<CancellationToken>())).ThrowsAsync(ScriptException.NotFoundError("No instance matches 'x'"));
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("stop", new JsonObject { ["target"] = "x" }));

        Assert.Equal("NotFoundError", failure.Kind);
        Assert.Contains("No instance matches", failure.Message);
    }

    [Fact]
    public async Task UnexpectedExceptionsAreInternalErrors()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.List(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("list"));

        Assert.Equal(IpcErrorCode.InternalError, failure.Code);
        Assert.Equal("boom", failure.Message);
    }

    [Fact]
    public async Task InvalidJsonGetsAParseErrorAndTheConnectionSurvives()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        RawConnection raw = await harness.Raw();

        await raw.Send("this is not json\n");
        JsonObject? error = await raw.ReadMessage();
        await raw.Send("""{"jsonrpc":"2.0","id":1,"method":"list"}""" + "\n");
        JsonObject? ok = await raw.ReadMessage();

        Assert.Equal(-32700, error!["error"]!["code"]!.GetValue<int>());
        Assert.NotNull(ok!["result"]);
    }

    [Fact]
    public async Task BatchRequestsAreRejected()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        RawConnection raw = await harness.Raw();

        await raw.Send("""[{"jsonrpc":"2.0","id":1,"method":"list"}]""" + "\n");
        JsonObject? error = await raw.ReadMessage();

        Assert.Equal(-32600, error!["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public async Task NotificationsGetNoResponse()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        RawConnection raw = await harness.Raw();

        await raw.Send("""{"jsonrpc":"2.0","method":"list"}""" + "\n");
        await raw.Send("""{"jsonrpc":"2.0","id":9,"method":"list"}""" + "\n");
        JsonObject? first = await raw.ReadMessage();

        Assert.Equal(9, first!["id"]!.GetValue<int>());
    }

    [Fact]
    public async Task ResponsesCarryTheRequestId()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        RawConnection raw = await harness.Raw();

        await raw.Send("""{"jsonrpc":"2.0","id":"abc","method":"list"}""" + "\n");
        JsonObject? response = await raw.ReadMessage();

        Assert.Equal("abc", response!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task OversizedMessageIsRejectedAndTheConnectionClosed()
    {
        await using IpcHarness harness = await IpcHarness.Start(limits: new IpcLimits { MaximumMessageBytes = 1024 });
        RawConnection raw = await harness.Raw();

        await raw.Send(new string('a', 4096) + "\n");
        JsonObject? error = await raw.ReadMessage();

        Assert.Equal(-32600, error!["error"]!["code"]!.GetValue<int>());
        Assert.True(await raw.IsClosed());
    }

    [Fact]
    public async Task MessageAtTheLimitIsServed()
    {
        string request = """{"jsonrpc":"2.0","id":1,"method":"list"}""";
        await using IpcHarness harness = await IpcHarness.Start(limits: new IpcLimits { MaximumMessageBytes = request.Length });
        harness.Gateway.Setup(gateway => gateway.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        RawConnection raw = await harness.Raw();

        await raw.Send(request + "\n");

        Assert.NotNull((await raw.ReadMessage())!["result"]);
    }

    [Fact]
    public async Task ClientRefusesToSendAnOversizedRequest()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("eval", new JsonObject { ["code"] = new string('x', 5 * 1024 * 1024) }));

        Assert.Contains("longer than", failure.Message);
    }

    [Fact]
    public async Task ConnectionsOverTheLimitAreRefused()
    {
        await using IpcHarness harness = await IpcHarness.Start(limits: new IpcLimits { MaximumConnections = 2 });
        RawConnection first = await harness.Raw();
        RawConnection second = await harness.Raw();
        await first.Send("""{"jsonrpc":"2.0","id":1,"method":"hello","params":{"protocol":1}}""" + "\n");
        await second.Send("""{"jsonrpc":"2.0","id":1,"method":"hello","params":{"protocol":1}}""" + "\n");
        Assert.NotNull(await first.ReadMessage());
        Assert.NotNull(await second.ReadMessage());

        RawConnection third = await harness.Raw();
        JsonObject? refusal = await third.ReadMessage();

        Assert.Contains("at most 2", refusal!["error"]!["message"]!.GetValue<string>());
        Assert.True(await third.IsClosed());
    }

    [Fact]
    public async Task ASlotFreesWhenAConnectionCloses()
    {
        await using IpcHarness harness = await IpcHarness.Start(limits: new IpcLimits { MaximumConnections = 1 });
        IIpcClient first = await harness.Client();
        await first.Call("hello", new JsonObject { ["protocol"] = 1 });
        await first.DisposeAsync();

        for (int attempt = 0; attempt < 50 && harness.Server.ConnectionCount > 0; attempt++)
        {
            await Task.Delay(20);
        }

        IIpcClient second = await harness.Client();
        JsonNode? result = await second.Call("hello", new JsonObject { ["protocol"] = 1 });
        Assert.NotNull(result);
    }

    [Fact]
    public async Task SocketHasMode0600()
    {
        await using IpcHarness harness = await IpcHarness.Start();

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(harness.SocketPath));
    }

    [Fact]
    public async Task ForeignPeersAreDroppedWithoutAReply()
    {
        Mock<IPeerCredentials> credentials = new();
        credentials.SetupGet(item => item.CurrentUser).Returns(1000);
        credentials.Setup(item => item.PeerUser(It.IsAny<Socket>())).Returns(1001);
        await using IpcHarness harness = await IpcHarness.Start(credentials: credentials.Object);
        RawConnection raw = await harness.Raw();

        await raw.Send("""{"jsonrpc":"2.0","id":1,"method":"hello","params":{"protocol":1}}""" + "\n");

        Assert.True(await raw.IsClosed());
    }

    [Fact]
    public async Task PeersWithUnknownCredentialsAreDropped()
    {
        Mock<IPeerCredentials> credentials = new();
        credentials.SetupGet(item => item.CurrentUser).Returns(1000);
        credentials.Setup(item => item.PeerUser(It.IsAny<Socket>())).Returns((int?)null);
        await using IpcHarness harness = await IpcHarness.Start(credentials: credentials.Object);
        RawConnection raw = await harness.Raw();

        Assert.True(await raw.IsClosed());
    }

    [Fact]
    public async Task ClientRefusesAServerOfAnotherUser()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        Mock<IPeerCredentials> credentials = new();
        credentials.SetupGet(item => item.CurrentUser).Returns(1000);
        credentials.Setup(item => item.PeerUser(It.IsAny<Socket>())).Returns(0);
        IpcClient client = new(credentials.Object, new IpcWire(), new IpcLimits());

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Connect(harness.SocketPath));

        Assert.Equal("PermissionError", failure.Kind);
        Assert.Contains("another user", failure.Message);
    }

    [Fact]
    public async Task ConnectingToAMissingSocketIsATransportFailure()
    {
        using TemporaryFolder folder = new();
        IIpcClient client = new IIpcClient.Factory().Create();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Connect(folder.Combine("none.sock")));

        Assert.True(failure.Transport);
    }

    [Fact]
    public async Task CallBeforeConnectThrows()
    {
        IIpcClient client = new IIpcClient.Factory().Create();

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await client.Call("list"));
    }

    [Fact]
    public async Task GuardedMethodsAreRefusedOnTheDefaultRuntime()
    {
        await using IpcHarness harness = await IpcHarness.Start(headless: false, remoteControl: false);
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("eval", new JsonObject { ["code"] = "1" }));

        Assert.Equal("PermissionError", failure.Kind);
        harness.Gateway.Verify(gateway => gateway.Eval(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GuardedMethodsWorkWithRemoteControl()
    {
        await using IpcHarness harness = await IpcHarness.Start(headless: false, remoteControl: true);
        harness.Gateway.Setup(gateway => gateway.Eval("1 + 1", null, It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(JsonValue.Create(2));
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("eval", new JsonObject { ["code"] = "1 + 1" });

        Assert.Equal(2, result!["value"]!.GetValue<int>());
    }

    [Fact]
    public async Task GuardedMethodsWorkOnHeadlessRuntimes()
    {
        await using IpcHarness harness = await IpcHarness.Start(headless: true);
        harness.Gateway.Setup(gateway => gateway.Call("i1", "Add", It.IsAny<IReadOnlyList<JsonNode?>>(), It.IsAny<CancellationToken>())).ReturnsAsync(JsonValue.Create(5));
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("call", new JsonObject { ["target"] = "i1", ["fn"] = "Add", ["args"] = new JsonArray(2, 3) });

        Assert.Equal(5, result!["value"]!.GetValue<int>());
    }

    [Fact]
    public async Task InspectStateIsRefusedOnTheDefaultRuntimeButPlainInspectIsNot()
    {
        await using IpcHarness harness = await IpcHarness.Start(headless: false);
        harness.Gateway.Setup(gateway => gateway.Inspect("i1", null, false, It.IsAny<CancellationToken>())).ReturnsAsync("window Main");
        IIpcClient client = await harness.Client();

        JsonNode? plain = await client.Call("inspect", new JsonObject { ["target"] = "i1" });
        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("inspect", new JsonObject { ["target"] = "i1", ["state"] = true }));

        Assert.Equal("window Main", plain!["outline"]!.GetValue<string>());
        Assert.True(plain["untrusted"]!.GetValue<bool>());
        Assert.Equal("PermissionError", failure.Kind);
    }

    [Fact]
    public async Task ManyConcurrentRequestsAreAnsweredToTheirCallers()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Inspect(It.IsAny<string>(), null, false, It.IsAny<CancellationToken>())).Returns<string, string?, bool, CancellationToken>(async (target, _, _, _) =>
        {
            await Task.Delay(Random.Shared.Next(1, 20));
            return $"outline of {target}";
        });
        IIpcClient client = await harness.Client();

        string[] answers = await Task.WhenAll(Enumerable.Range(0, 40).Select(async index => (await client.Call("inspect", new JsonObject { ["target"] = $"i{index}" }))!["outline"]!.GetValue<string>()));

        Assert.Equal(Enumerable.Range(0, 40).Select(index => $"outline of i{index}"), answers);
    }

    [Fact]
    public async Task ASlowRequestDoesNotBlockOthersOnTheSameConnection()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        TaskCompletionSource release = new();
        harness.Gateway.Setup(gateway => gateway.Run(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).Returns(async () =>
        {
            await release.Task;
            return new RunOutcome { Id = "i1", ExitCode = 0 };
        });
        harness.Gateway.Setup(gateway => gateway.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        IIpcClient client = await harness.Client();

        Task<JsonNode?> slow = client.Call("run", new JsonObject { ["file"] = "/a.ctrl", ["wait"] = true }).AsTask();
        JsonNode? quick = await client.Call("list");
        release.SetResult();

        Assert.NotNull(quick);
        Assert.Equal("i1", (await slow)!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task ShutdownRepliesOkAndRequestsStop()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("shutdown");

        Assert.Equal("ok", result!.GetValue<string>());
        Assert.True(harness.Lifetime.StopRequested.IsCompleted);
    }

    [Fact]
    public async Task StoppingTheServerClosesConnectionsAndRemovesTheSocket()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();
        await client.Call("hello", new JsonObject { ["protocol"] = 1 });

        await harness.Server.Stop();

        Assert.False(File.Exists(harness.SocketPath));
        Assert.Equal(client.Closed, await Task.WhenAny(client.Closed, Task.Delay(5000)));
    }

    [Fact]
    public async Task PendingCallsFailWhenTheServerStops()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        TaskCompletionSource never = new();
        harness.Gateway.Setup(gateway => gateway.Run(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).Returns(async (RunRequest _, CancellationToken token) =>
        {
            await never.Task.WaitAsync(token);
            return new RunOutcome();
        });
        IIpcClient client = await harness.Client();

        Task<JsonNode?> pending = client.Call("run", new JsonObject { ["file"] = "/a.ctrl", ["wait"] = true }).AsTask();
        DateTime end = DateTime.UtcNow.AddSeconds(10);
        while (!harness.Gateway.Invocations.Any(invocation => invocation.Method.Name == nameof(IInstanceGateway.Run)) && DateTime.UtcNow < end)
        {
            await Task.Delay(10);
        }
        await harness.Server.Stop();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await pending);
        Assert.True(failure.Transport);
    }

    [Fact]
    public async Task StopIsIdempotent()
    {
        await using IpcHarness harness = await IpcHarness.Start();

        await harness.Server.Stop();
        await harness.Server.Stop();

        Assert.Null(harness.Server.SocketPath);
    }

    [Fact]
    public async Task StartingTwiceOnALiveSocketFails()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IpcServer second = new(new IpcMethodTable(), new RemoteControlPolicy(true, false), new PeerCredentials(), new IpcWire(), new IpcLimits());

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => second.Start(harness.SocketPath));

        Assert.Contains("already listening", failure.Message);
    }

    [Fact]
    public async Task AStaleSocketFileIsReplaced()
    {
        using TemporaryFolder folder = new();
        string path = folder.Combine("stale.sock");
        File.WriteAllText(path, "left behind");

        Assert.True(File.Exists(path));
        await using IpcServer server = new(new IpcMethodTable(), new RemoteControlPolicy(true, false), new PeerCredentials(), new IpcWire(), new IpcLimits());

        server.Start(path);

        Assert.Equal(path, server.SocketPath);
    }

    [Fact]
    public async Task StartingTwiceOnTheSameServerThrows()
    {
        await using IpcHarness harness = await IpcHarness.Start();

        Assert.Throws<InvalidOperationException>(() => harness.Server.Start(harness.Folder.Combine("other.sock")));
    }

    [Fact]
    public async Task RunReturnsTheInstanceId()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Run(It.Is<RunRequest>(request => request.File == "/a.ctrl" && request.Arguments.SequenceEqual(new[] { "x", "--y" }) && request.Name == "n" && !request.Wait), It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome { Id = "i9" });
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("run", new JsonObject { ["file"] = "/a.ctrl", ["args"] = new JsonArray("x", "--y"), ["name"] = "n" });

        Assert.Equal("i9", result!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunWithWaitReturnsExitCodeAndResult()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Run(It.Is<RunRequest>(request => request.Wait), It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome { Id = "i1", ExitCode = 3, Result = JsonValue.Create("done"), Error = "oops" });
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("run", new JsonObject { ["file"] = "/a.ctrl", ["wait"] = true });

        Assert.Equal(3, result!["exitCode"]!.GetValue<int>());
        Assert.Equal("done", result["result"]!.GetValue<string>());
        Assert.Equal("oops", result["error"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunWithDiagnosticsReturnsThemWithoutStarting()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        Diagnostic diagnostic = new() { Code = "E0204", Message = "unknown property", Span = new SourceText("/a.ctrl", "Text\n").GetSpan(0, 4) };
        harness.Gateway.Setup(gateway => gateway.Run(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome { Diagnostics = [diagnostic] });
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("run", new JsonObject { ["file"] = "/a.ctrl" });

        Assert.Null(result!["id"]);
        Assert.Equal("E0204", result["diagnostics"]![0]!["code"]!.GetValue<string>());
    }

    [Fact]
    public async Task RunDeclinedIsAPermissionError()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Run(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome { Refusal = "approval declined", RefusalCode = 77 });
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("run", new JsonObject { ["file"] = "/a.ctrl" }));

        Assert.Equal("PermissionError", failure.Kind);
        Assert.Equal(77, failure.Details!["exitCode"]!.GetValue<int>());
    }

    [Fact]
    public async Task RunUsageProblemIsInvalidParams()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Run(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome { Refusal = "missing argument", RefusalCode = 64 });
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("run", new JsonObject { ["file"] = "/a.ctrl" }));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public async Task RunHelpReturnsTheUsage()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Run(It.IsAny<RunRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome { Usage = "Usage: ctrl x.ctrl [name]" });
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("run", new JsonObject { ["file"] = "/x.ctrl", ["args"] = new JsonArray("--help") });

        Assert.Equal("Usage: ctrl x.ctrl [name]", result!["usage"]!.GetValue<string>());
    }

    [Fact]
    public async Task StopPassesTargetAndAll()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Stop(null, true, It.IsAny<CancellationToken>())).ReturnsAsync(["i1", "i2"]);
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("stop", new JsonObject { ["all"] = true });

        Assert.Equal(["i1", "i2"], result!["stopped"]!.AsArray().Select(id => id!.GetValue<string>()));
    }

    [Fact]
    public async Task StopWithoutTargetOrAllIsInvalidParams()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("stop"));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public async Task ReloadReturnsTheReport()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Reload("i1", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["applied"] = true });
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("reload", new JsonObject { ["target"] = "i1" });

        Assert.True(result!["applied"]!.GetValue<bool>());
    }

    [Fact]
    public async Task InputParsesTheActionBeforeCallingTheGateway()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        InputRequest? seen = null;
        harness.Gateway.Setup(gateway => gateway.Input(It.IsAny<InputRequest>(), It.IsAny<CancellationToken>())).Callback<InputRequest, CancellationToken>((request, _) => seen = request).ReturnsAsync(["Text Count: 1"]);
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("input", new JsonObject { ["target"] = "i1", ["action"] = "click", ["arguments"] = new JsonArray("AddButton") });

        Assert.Equal(UiInputKind.Click, seen!.Action.Kind);
        Assert.Equal("AddButton", seen.Action.Target);
        Assert.Equal("Text Count: 1", result!["changed"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task InputWithABadActionIsInvalidParams()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("input", new JsonObject { ["target"] = "i1", ["action"] = "poke", ["arguments"] = new JsonArray() }));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public async Task ScreenshotReturnsThePath()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Screenshot("i1", "Main", "/o.png", It.IsAny<CancellationToken>())).ReturnsAsync("/o.png");
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("screenshot", new JsonObject { ["target"] = "i1", ["window"] = "Main", ["path"] = "/o.png" });

        Assert.Equal("/o.png", result!["path"]!.GetValue<string>());
    }

    [Fact]
    public async Task TestReturnsOneResultPerTest()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Test(It.Is<TestRunRequest>(request => request.File == "/a.ctrl" && request.Filter == "Adds"), It.IsAny<CancellationToken>())).ReturnsAsync(new TestReport { File = "/a.ctrl", Results = [new TestOutcome { Name = "Adds", Passed = true }, new TestOutcome { Name = "Subtracts", Passed = false, Message = "expected 1", Location = "/a.ctrl:9" }] });
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("test", new JsonObject { ["file"] = "/a.ctrl", ["filter"] = "Adds" });

        Assert.False(result!["ok"]!.GetValue<bool>());
        Assert.Equal(2, result["results"]!.AsArray().Count);
        Assert.Equal("expected 1", result["results"]![1]!["message"]!.GetValue<string>());
        Assert.True(result["results"]![1]!["untrusted"]!.GetValue<bool>());
    }

    [Fact]
    public async Task TrustForwardsTheAction()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        harness.Gateway.Setup(gateway => gateway.Trust("request", "/a.ctrl", It.IsAny<CancellationToken>())).ReturnsAsync(new JsonObject { ["requested"] = true, ["approved"] = false });
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("trust", new JsonObject { ["path"] = "/a.ctrl" });

        Assert.True(result!["requested"]!.GetValue<bool>());
        Assert.False(result["approved"]!.GetValue<bool>());
    }

    [Fact]
    public async Task LogsReadReturnsEntriesInTheDocumentedShape()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        LogEntry entry = new() { Time = new DateTimeOffset(2026, 11, 21, 9, 14, 3, 512, TimeSpan.Zero), Instance = "i7", Level = "Error", Message = "Cannot read 'Descripton' on TodoItem", Kind = "TypeError", File = "/a.ctrl", Line = 41, Column = 22, StackTrace = ["Add (todo.ctrl:41)"] };
        harness.Gateway.Setup(gateway => gateway.ReadLogs("i7", 50, It.IsAny<CancellationToken>())).ReturnsAsync([entry]);
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("logs.read", new JsonObject { ["target"] = "i7", ["count"] = 50 });

        JsonNode logged = result!["entries"]![0]!;
        Assert.Equal("2026-11-21T09:14:03.512Z", logged["time"]!.GetValue<string>());
        Assert.Equal("error", logged["level"]!.GetValue<string>());
        Assert.Equal("TypeError", logged["kind"]!.GetValue<string>());
        Assert.Equal(41, logged["line"]!.GetValue<int>());
        Assert.Equal("Add (todo.ctrl:41)", logged["stack"]![0]!.GetValue<string>());
        Assert.True(logged["untrusted"]!.GetValue<bool>());
    }

    [Fact]
    public async Task LogsSubscribeStreamsLogAndStatusNotifications()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        Action<LogEntry>? onLog = null;
        Action<InstanceInfo>? onStatus = null;
        Mock<IDisposable> handle = new();
        harness.Gateway.Setup(gateway => gateway.SubscribeLogs("i1", It.IsAny<Action<LogEntry>>(), It.IsAny<Action<InstanceInfo>>())).Callback<string, Action<LogEntry>, Action<InstanceInfo>>((_, log, status) =>
        {
            onLog = log;
            onStatus = status;
        }).Returns(handle.Object);
        IIpcClient client = await harness.Client();
        TaskCompletionSource<(string Method, JsonObject Parameters)> logArrived = new();
        TaskCompletionSource<(string Method, JsonObject Parameters)> statusArrived = new();
        client.Notified += (method, parameters) => (method == "log" ? logArrived : statusArrived).TrySetResult((method, parameters));

        JsonNode? subscribed = await client.Call("logs.subscribe", new JsonObject { ["target"] = "i1" });
        onLog!(new LogEntry { Time = DateTimeOffset.UtcNow, Instance = "i1", Level = "Print", Message = "hello" });
        onStatus!(Info("i1", "stopped"));

        (string _, JsonObject log) = await logArrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        (string _, JsonObject status) = await statusArrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(subscribed!["subscription"]!.GetValue<long>(), log["subscription"]!.GetValue<long>());
        Assert.Equal("hello", log["entry"]!["message"]!.GetValue<string>());
        Assert.Equal("print", log["entry"]!["level"]!.GetValue<string>());
        Assert.Equal("stopped", status["instance"]!["status"]!.GetValue<string>());
    }

    [Fact]
    public async Task ClosingTheConnectionEndsTheSubscription()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        Mock<IDisposable> handle = new();
        harness.Gateway.Setup(gateway => gateway.SubscribeLogs("i1", It.IsAny<Action<LogEntry>>(), It.IsAny<Action<InstanceInfo>>())).Returns(handle.Object);
        IIpcClient client = await harness.Client();
        await client.Call("logs.subscribe", new JsonObject { ["target"] = "i1" });

        await client.DisposeAsync();

        for (int attempt = 0; attempt < 100; attempt++)
        {
            try
            {
                handle.Verify(item => item.Dispose(), Times.Once);
                return;
            }
            catch (MockException)
            {
                await Task.Delay(20);
            }
        }

        handle.Verify(item => item.Dispose(), Times.Once);
    }

    [Fact]
    public async Task UnsubscribeEndsTheSubscription()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        Mock<IDisposable> handle = new();
        harness.Gateway.Setup(gateway => gateway.SubscribeLogs("i1", It.IsAny<Action<LogEntry>>(), It.IsAny<Action<InstanceInfo>>())).Returns(handle.Object);
        IIpcClient client = await harness.Client();
        JsonNode? subscribed = await client.Call("logs.subscribe", new JsonObject { ["target"] = "i1" });

        JsonNode? removed = await client.Call("logs.unsubscribe", new JsonObject { ["subscription"] = subscribed!["subscription"]!.GetValue<long>() });
        JsonNode? again = await client.Call("logs.unsubscribe", new JsonObject { ["subscription"] = subscribed["subscription"]!.GetValue<long>() });

        Assert.True(removed!["removed"]!.GetValue<bool>());
        Assert.False(again!["removed"]!.GetValue<bool>());
        handle.Verify(item => item.Dispose(), Times.Once);
    }

    [Fact]
    public async Task CheckReturnsTheDiagnosticsObject()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        string file = harness.Folder.Write("A.ctrl", "function Main()\n  Prnt(1)\n");
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("check", new JsonObject { ["file"] = file });

        Assert.Equal(file, result!["file"]!.GetValue<string>());
        Assert.False(result["ok"]!.GetValue<bool>());
        Assert.NotEmpty(result["diagnostics"]!.AsArray());
        Assert.NotNull(result["diagnostics"]![0]!["code"]);
        Assert.NotNull(result["diagnostics"]![0]!["line"]);
    }

    [Fact]
    public async Task CheckOfACleanFileIsOk()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        string file = harness.Folder.Write("A.ctrl", "function Main()\n  Print(\"hi\")\n");
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("check", new JsonObject { ["file"] = file });

        Assert.True(result!["ok"]!.GetValue<bool>());
        Assert.Empty(result["diagnostics"]!.AsArray());
    }

    [Fact]
    public async Task OutlineListsEntities()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        string file = harness.Folder.Write("A.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n");
        IIpcClient client = await harness.Client();

        JsonNode? result = await client.Call("outline", new JsonObject { ["file"] = file });

        Assert.Equal(["Add", "Main"], result!["entities"]!.AsArray().Select(entity => entity!["name"]!.GetValue<string>()));
    }

    [Fact]
    public async Task CheckWithoutAFileIsInvalidParams()
    {
        await using IpcHarness harness = await IpcHarness.Start();
        IIpcClient client = await harness.Client();

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("check"));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }
}
