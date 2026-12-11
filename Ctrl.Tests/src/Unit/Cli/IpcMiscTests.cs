namespace Markwardt.ControlScript.Tests;

public sealed class IpcMiscTests
{
    private IpcEncoder Encoder()
        => new(new DiagnosticRenderer(), new JsonFormat());

    [Fact]
    public void LogEncodingFollowsTheDocumentedShape()
    {
        LogEntry entry = new() { Time = new DateTimeOffset(2026, 11, 21, 9, 14, 3, 512, TimeSpan.Zero), Sequence = 77, Instance = "i7", Level = "Error", Message = "m", Kind = "TypeError", File = "/f.ctrl", Line = 41, Column = 22, StackTrace = ["a", "b"], Data = new IntegerValue(5) };

        JsonObject json = Encoder().Log(entry);

        Assert.Equal(["time", "sequence", "instance", "level", "message", "kind", "file", "line", "column", "stack", "data", "untrusted"], json.Select(pair => pair.Key));
        Assert.Equal("2026-11-21T09:14:03.512Z", json["time"]!.GetValue<string>());
        Assert.Equal(77, json["sequence"]!.GetValue<long>());
        Assert.Equal("error", json["level"]!.GetValue<string>());
        Assert.Equal(5, json["data"]!.GetValue<int>());
    }

    [Fact]
    public void LogEncodingUsesNullsForMissingParts()
    {
        JsonObject json = Encoder().Log(new LogEntry { Time = DateTimeOffset.UtcNow, Instance = "i", Level = "Print", Message = "m" });

        Assert.Null(json["kind"]);
        Assert.Null(json["file"]);
        Assert.Null(json["line"]);
        Assert.Null(json["data"]);
        Assert.Empty(json["stack"]!.AsArray());
    }

    [Fact]
    public void LogTimesAreConvertedToUtc()
    {
        JsonObject json = Encoder().Log(new LogEntry { Time = new DateTimeOffset(2026, 11, 21, 12, 0, 0, TimeSpan.FromHours(3)), Instance = "i", Level = "Print", Message = "m" });

        Assert.Equal("2026-11-21T09:00:00.000Z", json["time"]!.GetValue<string>());
    }

    [Fact]
    public void ValuesWithNoJsonFormAreDescribed()
    {
        JsonNode? json = Encoder().Value(new FunctionValue(new Mock<IScriptCallable>().Object));

        Assert.Equal(JsonValueKind.String, json!.GetValueKind());
    }

    [Theory]
    [InlineData(5)]
    [InlineData(2.5)]
    public void NumbersEncodeAsNumbers(double number)
    {
        ScriptValue value = number % 1 == 0 ? new IntegerValue((long)number) : new NumberValue(number);

        Assert.Equal(number, Encoder().Value(value)!.GetValue<double>());
    }

    [Fact]
    public void InstanceEncodingHasAllFields()
    {
        JsonObject json = Encoder().Instance(new InstanceInfo { Id = "i1", Name = "n", File = "/f", Status = "running", StartedAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), Windows = 3, ExitCode = 2, Description = "d" });

        Assert.Equal(["id", "name", "file", "description", "status", "startedAt", "windows", "exitCode"], json.Select(pair => pair.Key));
        Assert.Equal(3, json["windows"]!.GetValue<int>());
    }

    [Fact]
    public void TestEncodingMarksFailureMessagesUntrusted()
    {
        JsonObject failed = Encoder().Test(new TestOutcome { Name = "T", Passed = false, Message = "m" });
        JsonObject passed = Encoder().Test(new TestOutcome { Name = "T", Passed = true });

        Assert.True(failed["untrusted"]!.GetValue<bool>());
        Assert.False(passed["untrusted"]!.GetValue<bool>());
    }

    [Fact]
    public void ReloadEncodingIncludesEverySection()
    {
        JsonObject json = Encoder().Reload(new ReloadReport { Applied = false, RejectedReason = "errors", WaitingForApproval = true });

        Assert.False(json["applied"]!.GetValue<bool>());
        Assert.Equal("errors", json["rejectedReason"]!.GetValue<string>());
        Assert.True(json["waitingForApproval"]!.GetValue<bool>());
        foreach (string section in new[] { "diagnostics", "entitiesAdded", "entitiesRemoved", "statesKept", "statesNew", "statesDropped", "statesReset", "functionsChanged", "windowsRebuilt", "warnings" })
        {
            Assert.NotNull(json[section]);
        }
    }

    [Fact]
    public void DiagnosticsEncodingMatchesTheCheckJsonShape()
    {
        DiagnosticReport report = new() { File = "/a.ctrl", Diagnostics = [new Diagnostic { Code = "E0204", Message = "unknown property 'Colour'", Span = new SourceText("/a.ctrl", "Colour\n").GetSpan(0, 6), Hint = "did you mean 'Color'?" }] };

        JsonObject json = Encoder().Diagnostics(report);

        Assert.Equal("/a.ctrl", json["file"]!.GetValue<string>());
        Assert.False(json["ok"]!.GetValue<bool>());
        Assert.Equal("E0204", json["diagnostics"]![0]!["code"]!.GetValue<string>());
        Assert.Equal("did you mean 'Color'?", json["diagnostics"]![0]!["hint"]!.GetValue<string>());
    }

    [Fact]
    public async Task SessionWritesNotificationsAndTracksResources()
    {
        using MemoryStream stream = new();
        using IpcSession session = new(1, stream, new IpcWire(), CancellationToken.None);
        Mock<IDisposable> resource = new();

        await session.Notify("log", new JsonObject { ["a"] = 1 });
        session.Track(resource.Object);
        session.Dispose();

        Assert.Contains("\"method\":\"log\"", Encoding.UTF8.GetString(stream.ToArray()));
        resource.Verify(item => item.Dispose(), Times.Once);
        Assert.True(session.Closed.IsCancellationRequested);
    }

    [Fact]
    public void ResourcesTrackedAfterCloseAreDisposedImmediately()
    {
        using MemoryStream stream = new();
        IpcSession session = new(1, stream, new IpcWire(), CancellationToken.None);
        session.Dispose();
        Mock<IDisposable> resource = new();

        session.Track(resource.Object);

        resource.Verify(item => item.Dispose(), Times.Once);
    }

    [Fact]
    public async Task SessionDoesNotWriteAfterClosing()
    {
        using MemoryStream stream = new();
        IpcSession session = new(1, stream, new IpcWire(), CancellationToken.None);
        session.Dispose();

        await session.Notify("log", null);

        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public async Task SessionClosesWhenTheServerStops()
    {
        using MemoryStream stream = new();
        using CancellationTokenSource stopping = new();
        using IpcSession session = new(1, stream, new IpcWire(), stopping.Token);

        await stopping.CancelAsync();

        Assert.True(session.Closed.IsCancellationRequested);
    }

    [Fact]
    public async Task RuntimeLifetimeCompletesOnRequest()
    {
        RuntimeLifetime lifetime = new();

        Assert.False(lifetime.StopRequested.IsCompleted);
        lifetime.RequestStop();
        lifetime.RequestStop();

        await lifetime.StopRequested;
    }

    [Fact]
    public async Task RemoteStoreAdminMapsEntries()
    {
        Mock<IIpcClient> client = new();
        client.Setup(item => item.Call("store", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).ReturnsAsync(JsonNode.Parse("""{"entries":[{"key":"a","value":[1],"version":4}]}"""));
        RemoteStoreAdmin admin = new(client.Object);

        IReadOnlyList<StoreEntry> entries = await admin.List("p/");

        Assert.Equal("a", entries[0].Key);
        Assert.Equal("[1]", entries[0].Json);
        Assert.Equal(4, entries[0].Version);
    }

    [Fact]
    public async Task RemoteStoreAdminGetOfAMissingKeyIsNull()
    {
        Mock<IIpcClient> client = new();
        client.Setup(item => item.Call("store", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).ReturnsAsync(JsonNode.Parse("""{"found":false}"""));

        Assert.Null(await new RemoteStoreAdmin(client.Object).Get("k"));
    }

    [Fact]
    public async Task RemoteStoreAdminSetSendsParsedJson()
    {
        Mock<IIpcClient> client = new();
        JsonObject? seen = null;
        client.Setup(item => item.Call("store", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Callback<string, JsonObject?, CancellationToken>((_, parameters, _) => seen = parameters).ReturnsAsync(JsonNode.Parse("""{"ok":true}"""));

        await new RemoteStoreAdmin(client.Object).Set("k", "{\"a\":1}");

        Assert.Equal("set", seen!["action"]!.GetValue<string>());
        Assert.Equal(1, seen["value"]!["a"]!.GetValue<int>());
    }

    [Fact]
    public async Task RemoteStoreAdminRejectsInvalidJsonBeforeSending()
    {
        Mock<IIpcClient> client = new();

        await Assert.ThrowsAsync<ScriptException>(async () => await new RemoteStoreAdmin(client.Object).Set("k", "{bad"));

        client.Verify(item => item.Call(It.IsAny<string>(), It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoteStoreAdminStorageCallsSendTheAction()
    {
        Mock<IIpcClient> client = new();
        List<JsonObject?> sent = [];
        client.Setup(item => item.Call("storage", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Callback<string, JsonObject?, CancellationToken>((_, parameters, _) => sent.Add(parameters)).ReturnsAsync(JsonNode.Parse("""{"reset":true,"found":true}"""));
        RemoteStoreAdmin admin = new(client.Object);

        await admin.StorageList("Todos");
        await admin.StorageShow("Todos", "count");
        bool reset = await admin.StorageReset("Todos", "count");
        await admin.StorageExport("Todos");

        Assert.True(reset);
        Assert.Equal(["list", "show", "reset", "export"], sent.Select(parameters => parameters!["action"]!.GetValue<string>()));
    }

    [Fact]
    public async Task RemoteStoreListenerSubscribesOnFirstReadAndFiltersBySubscription()
    {
        Mock<IIpcClient> client = new();
        client.Setup(item => item.Call("store", It.IsAny<JsonObject?>(), It.IsAny<CancellationToken>())).Returns(() =>
        {
            _ = Task.Run(() =>
            {
                client.Raise(item => item.Notified += null, "store", JsonNode.Parse("""{"subscription":99,"key":"other","kind":"set","value":1,"writer":"x"}""")!.AsObject());
                client.Raise(item => item.Notified += null, "store", JsonNode.Parse("""{"subscription":7,"key":"mine","kind":"set","value":2,"writer":"x"}""")!.AsObject());
            });
            return ValueTask.FromResult<JsonNode?>(JsonNode.Parse("""{"subscription":7}"""));
        });
        using RemoteStoreListener listener = new(client.Object, "p/");

        StoreChangeEvent? change = await listener.Next().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("mine", change!.Key);
        Assert.Equal("2", change.Json);
    }

    [Fact]
    public async Task PollingListenerReportsAddedChangedAndRemovedKeys()
    {
        Mock<IStoreAdmin> admin = new();
        Queue<IReadOnlyList<StoreEntry>> states = new([
            [new StoreEntry { Key = "a", Json = "1", Version = 1 }, new StoreEntry { Key = "b", Json = "1", Version = 1 }],
            [new StoreEntry { Key = "a", Json = "2", Version = 2 }, new StoreEntry { Key = "c", Json = "1", Version = 1 }],
        ]);
        admin.Setup(item => item.List("", It.IsAny<CancellationToken>())).ReturnsAsync(() => states.Count > 1 ? states.Dequeue() : states.Peek());
        using PollingStoreListener listener = new(admin.Object, string.Empty, TimeSpan.FromMilliseconds(10));

        List<string> seen = [];
        for (int index = 0; index < 3; index++)
        {
            StoreChangeEvent change = (await listener.Next().AsTask().WaitAsync(TimeSpan.FromSeconds(5)))!;
            seen.Add($"{change.Kind} {change.Key}");
        }

        Assert.Equal(["set a", "set c", "remove b"], seen);
    }

    [Fact]
    public async Task PollingListenerEndsOnCancellation()
    {
        Mock<IStoreAdmin> admin = new();
        admin.Setup(item => item.List(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using PollingStoreListener listener = new(admin.Object, string.Empty, TimeSpan.FromMilliseconds(10));
        using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(100));

        Assert.Null(await listener.Next(cancellation.Token));
    }
}
