namespace Markwardt.AutoSystem.Tests;

public sealed class RemoteTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly ManualClock clock = new();
    private readonly Mock<IAgentService> agents = new();
    private readonly Pairing pairing;

    public RemoteTests()
        => pairing = new(folder.File("remote/devices.json"), clock);

    public void Dispose()
        => folder.Dispose();

    private async Task<string> Token()
        => (await pairing.Pair(await pairing.Start(), "phone"))!;

    private Task<RemoteReply> Ask(string method, string path, string? token, params (string Name, string Value)[] body)
    {
        JsonObject content = [];
        foreach ((string name, string value) in body)
        {
            content[name] = value;
        }

        return new RemoteApi(pairing, agents.Object).Handle(method, path, token, content);
    }

    [Fact]
    public async Task ADeviceIsPairedOnceWithTheCodeAndKeepsItsToken()
    {
        string code = await pairing.Start();
        Assert.Matches("^[0-9]{8}$", code);
        string token = (await pairing.Pair(code, new string('n', 200)))!;
        Assert.Equal(64, token.Length);
        Assert.Null(await pairing.Pair(code, "again"));
        Assert.True(await pairing.Allows(token));
        Assert.False(await pairing.Allows(token + "0"));
        Assert.Equal(60, Assert.Single(await pairing.Devices()).Length);
        Assert.DoesNotContain(token, await File.ReadAllTextAsync(folder.File("remote/devices.json")));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(folder.File("remote/devices.json")));

        await pairing.Clear();
        Assert.False(await pairing.Allows(token));
    }

    [Fact]
    public async Task ACodeExpiresAndIsVoidedAfterFiveWrongTries()
    {
        string code = await pairing.Start();
        clock.Now += TimeSpan.FromMinutes(11);
        Assert.Null(await pairing.Pair(code, "late"));

        code = await pairing.Start();
        for (int attempt = 0; attempt < 5; attempt++)
        {
            Assert.Null(await pairing.Pair("wrong", "guesser"));
        }

        Assert.Null(await pairing.Pair(code, "right but too late"));
    }

    [Fact]
    public async Task AFileThatCannotBeReadLetsNobodyIn()
    {
        Directory.CreateDirectory(folder.File("remote"));
        await File.WriteAllTextAsync(folder.File("remote/devices.json"), "not json");
        Assert.False(await pairing.Allows("x"));
        Assert.Empty(await pairing.Devices());
    }

    [Fact]
    public async Task NothingIsToldWithoutAPairedToken()
    {
        Assert.Equal(401, (await Ask("GET", "state", null)).Status);
        Assert.Equal(401, (await Ask("POST", "sessions", "guess", ("text", "hi"))).Status);
        Assert.Equal(403, (await Ask("POST", "pair", null, ("code", "00000000"), ("name", "x"))).Status);
        Assert.Equal(400, (await Ask("POST", "pair", null)).Status);
        agents.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task APairedPhoneSeesTheWorkAndCanSteerIt()
    {
        string code = await pairing.Start();
        string token = (await Ask("POST", "pair", null, ("code", code), ("name", "x"))).Body["token"]!.GetValue<string>();
        agents.Setup(item => item.List(It.IsAny<CancellationToken>())).ReturnsAsync([new SessionSummary { Id = "a", Name = "Notes", Working = true, Step = "ls" }, new SessionSummary { Id = "b", CompletedAt = DateTimeOffset.UnixEpoch }]);
        agents.Setup(item => item.Questions(It.IsAny<CancellationToken>())).ReturnsAsync([new PendingQuestion(3, "Which?", DateTimeOffset.UnixEpoch)]);
        agents.Setup(item => item.Conversation("a", 40, It.IsAny<CancellationToken>())).ReturnsAsync([new AgentEvent { Session = "a", Kind = "input", Text = "hi" }, new AgentEvent { Session = "a", Kind = "message", Text = "done" }]);
        agents.Setup(item => item.Create(null, It.IsAny<CancellationToken>())).ReturnsAsync("new");
        agents.Setup(item => item.Answer(3, "this", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        RemoteReply state = await Ask("GET", "state", token);
        Assert.Equal("ls", Assert.Single(state.Body["sessions"]!.AsArray())!["step"]!.GetValue<string>());
        Assert.Equal("Which?", state.Body["questions"]![0]!["text"]!.GetValue<string>());
        Assert.Equal(2, (await Ask("GET", "sessions/a", token)).Body["entries"]!.AsArray().Count);
        Assert.Equal("new", (await Ask("POST", "sessions", token, ("text", "open notes"))).Body["id"]!.GetValue<string>());
        Assert.Equal(200, (await Ask("POST", "sessions/a/send", token, ("text", "faster"))).Status);
        Assert.Equal(200, (await Ask("POST", "sessions/a/stop", token)).Status);
        Assert.Equal(200, (await Ask("POST", "questions/3", token, ("answer", "this"))).Status);
        Assert.Equal(404, (await Ask("POST", "questions/4", token, ("answer", "this"))).Status);
        Assert.Equal(404, (await Ask("GET", "elsewhere", token)).Status);
        Assert.Equal(400, (await Ask("POST", "sessions/a/send", token)).Status);

        agents.Verify(item => item.Send("new", "open notes", It.IsAny<string>(), null, It.IsAny<CancellationToken>()));
        agents.Verify(item => item.Interrupt("a", It.IsAny<CancellationToken>()));
        agents.Setup(item => item.Interrupt("gone", It.IsAny<CancellationToken>())).ThrowsAsync(new AgentServiceException("not open"));
        Assert.Equal(409, (await Ask("POST", "sessions/gone/stop", token)).Status);
        agents.Setup(item => item.Questions(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("no service"));
        Assert.Equal(503, (await Ask("GET", "state", token)).Status);
        agents.Setup(item => item.Questions(It.IsAny<CancellationToken>())).ThrowsAsync(new AgentServiceException("not running") { Disconnected = true });
        Assert.Equal(503, (await Ask("GET", "state", token)).Status);
    }

    [Fact]
    public async Task ANewQuestionSendsANotificationWithoutItsText()
    {
        RecordingHandler handler = new();
        using HttpClient client = new(handler);
        QuestionNotifier notifier = new(folder.File("notify"), client);
        PendingQuestion first = new(1, "secret question", DateTimeOffset.UnixEpoch);

        await notifier.Look([first]);
        Assert.Empty(handler.Sent);
        await File.WriteAllTextAsync(folder.File("notify"), "https://push.example/topic\n");
        await notifier.Look([first]);
        Assert.Empty(handler.Sent);
        await notifier.Look([first, new(2, "another secret", DateTimeOffset.UnixEpoch)]);

        (Uri address, string content) = Assert.Single(handler.Sent);
        Assert.Equal("https://push.example/topic", address.ToString());
        Assert.DoesNotContain("secret", content);
    }

    [Fact]
    public async Task ThePageAndItsRequestsAreServedOverHttps()
    {
        CertificateStore certificates = new(folder.File("certificate.pfx"));
        Assert.Matches("^([0-9A-F]{2}:){31}[0-9A-F]{2}$", certificates.Fingerprint());
        string token = await Token();
        agents.Setup(item => item.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        agents.Setup(item => item.Questions(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using CancellationTokenSource stop = new();
        TaskCompletionSource<int> port = new();
        Task serving = new RemoteServer(new RemoteApi(pairing, agents.Object), certificates).Serve(IPAddress.Loopback, 0, port.SetResult, stop.Token);

        using HttpClientHandler handler = new() { ServerCertificateCustomValidationCallback = (_, certificate, _, _) => certificate!.Thumbprint == certificates.Get().Thumbprint };
        using HttpClient client = new(handler) { BaseAddress = new Uri($"https://127.0.0.1:{await port.Task.WaitAsync(TimeSpan.FromSeconds(20))}/") };
        HttpResponseMessage page = await client.GetAsync("/");
        Assert.Contains("Auto System", await page.Content.ReadAsStringAsync());
        Assert.Contains("frame-ancestors 'none'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/state")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/other")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/pair", new StringContent("{", Encoding.UTF8, "application/json"))).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/state")).StatusCode);

        await stop.CancelAsync();
        await serving.WaitAsync(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task NothingIsWrittenWhenNothingChanges()
    {
        Assert.Null(await pairing.Pair("00000000", "stranger"));
        await pairing.Clear();
        Assert.False(File.Exists(folder.File("remote/devices.json")));

        await Token();
        DateTime written = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(folder.File("remote/devices.json"), written);
        Assert.Null(await pairing.Pair("00000000", "stranger"));
        Assert.Equal(written, File.GetLastWriteTimeUtc(folder.File("remote/devices.json")));
    }

    [Fact]
    public async Task AChangeWaitsForTheOneAnotherProgramIsMaking()
    {
        string token = await Token();
        Task clearing;
        await using (FileStream held = new(folder.File("remote/devices.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            clearing = new Pairing(folder.File("remote/devices.json"), clock).Clear();
            await Task.Delay(100);
            Assert.False(clearing.IsCompleted);
        }

        await clearing.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(await pairing.Allows(token));
    }

    [Fact]
    public async Task ANotificationThatFailedIsSentAgain()
    {
        RecordingHandler handler = new() { Status = HttpStatusCode.ServiceUnavailable };
        using HttpClient client = new(handler);
        QuestionNotifier notifier = new(folder.File("notify"), client);
        await File.WriteAllTextAsync(folder.File("notify"), "https://push.example/topic");
        PendingQuestion[] questions = [new(1, "q", DateTimeOffset.UnixEpoch)];

        await Assert.ThrowsAsync<HttpRequestException>(() => notifier.Look(questions));
        handler.Status = HttpStatusCode.OK;
        await notifier.Look(questions);
        await notifier.Look(questions);

        Assert.Equal(2, handler.Sent.Count);
    }

    [Fact]
    public async Task TheWatchGoesOnAfterATimeoutAndEndsWhenToldTo()
    {
        using CancellationTokenSource stop = new();
        int looks = 0;
        Mock<IQuestionNotifier> notifier = new();
        notifier.Setup(item => item.Look(It.IsAny<IReadOnlyList<PendingQuestion>>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                if (++looks == 1)
                {
                    throw new TaskCanceledException("The request timed out.");
                }

                stop.Cancel();
                return Task.CompletedTask;
            });
        agents.Setup(item => item.Questions(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await new QuestionWatch(agents.Object, notifier.Object, TimeSpan.FromMilliseconds(10)).Watch(stop.Token).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(2, looks);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(Uri Address, string Content)> Sent { get; } = [];

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Sent.Add((request.RequestUri!, await request.Content!.ReadAsStringAsync(cancellation)));
            return new(Status);
        }
    }
}
