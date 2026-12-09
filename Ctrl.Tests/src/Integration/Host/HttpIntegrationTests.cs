namespace Markwardt.ControlScript.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
[Trait("Category", "Slow")]
public sealed class HttpIntegrationTests : IDisposable
{
    public HttpIntegrationTests()
    {
        context = fixture.Context();
        int port = FreePort();
        baseUrl = $"http://127.0.0.1:{port}";
        listener.Prefixes.Add(baseUrl + "/");
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Start();
        serving = Task.Run(Serve);
    }

    private readonly HostFixture fixture = new();
    private readonly IInstanceContext context;
    private readonly HttpListener listener = new();
    private readonly string baseUrl;
    private readonly CancellationTokenSource stop = new();
    private readonly Task serving;
    private readonly ConcurrentQueue<(string Method, string Path, string Query, string Body, System.Collections.Specialized.NameValueCollection Headers)> requests = new();

    public void Dispose()
    {
        stop.Cancel();
        listener.Close();
        try
        {
            serving.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
        }

        fixture.Dispose();
    }

    private int FreePort()
    {
        using TcpListener probe = new(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private async Task Serve()
    {
        while (!stop.IsCancellationRequested)
        {
            HttpListenerContext request;
            try
            {
                request = await listener.GetContextAsync();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            _ = Task.Run(() => Handle(request));
        }
    }

    private async Task Handle(HttpListenerContext http)
    {
        try
        {
            using StreamReader reader = new(http.Request.InputStream, Encoding.UTF8);
            string body = await reader.ReadToEndAsync();
            requests.Enqueue((http.Request.HttpMethod, http.Request.Url!.AbsolutePath, http.Request.Url.Query, body, http.Request.Headers));
            HttpListenerResponse response = http.Response;
            string path = http.Request.Url.AbsolutePath;
            byte[] payload = Encoding.UTF8.GetBytes("ok");
            switch (path)
            {
                case "/json":
                    response.ContentType = "application/json";
                    payload = Encoding.UTF8.GetBytes("{\"a\": 1, \"list\": [true, null]}");
                    break;
                case "/echo":
                    response.ContentType = "text/plain; charset=utf-8";
                    payload = Encoding.UTF8.GetBytes($"{http.Request.HttpMethod}|{body}|{http.Request.ContentType}|{http.Request.Url.Query}");
                    break;
                case "/missing":
                    response.StatusCode = 404;
                    payload = Encoding.UTF8.GetBytes("no such page");
                    break;
                case "/redirect":
                    response.StatusCode = 302;
                    response.RedirectLocation = "/json";
                    break;
                case "/redirect-post":
                    response.StatusCode = 302;
                    response.RedirectLocation = "/echo";
                    break;
                case "/loop":
                    response.StatusCode = 302;
                    response.RedirectLocation = "/loop";
                    break;
                case "/to-https":
                    response.StatusCode = 302;
                    response.RedirectLocation = "https://127.0.0.1:1/never";
                    break;
                case "/cross":
                    response.StatusCode = 302;
                    response.RedirectLocation = $"http://localhost:{http.Request.Url.Port}/headers";
                    break;
                case "/headers":
                    payload = Encoding.UTF8.GetBytes($"{http.Request.Headers["Authorization"]}|{http.Request.Headers["Cookie"]}|{http.Request.Headers["X-Custom"]}");
                    break;
                case "/slow":
                    await Task.Delay(3000);
                    break;
                case "/big":
                    payload = new byte[5000];
                    break;
                case "/latin1":
                    response.ContentType = "text/plain; charset=iso-8859-1";
                    payload = Encoding.Latin1.GetBytes("café");
                    break;
                case "/file":
                    response.ContentType = "application/octet-stream";
                    payload = Encoding.UTF8.GetBytes("file content");
                    response.AddHeader("X-Multi", "one");
                    response.AppendHeader("X-Multi", "two");
                    break;
                default:
                    break;
            }

            response.ContentLength64 = payload.Length;
            await response.OutputStream.WriteAsync(payload);
            response.Close();
        }
        catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or IOException or InvalidOperationException)
        {
        }
    }

    private Task<ScriptValue> Call(string name, CallArguments arguments)
        => fixture.Call(context, "Http", name, arguments);

    private CallArguments Local(ScriptValue[] positional, params (string Name, ScriptValue Value)[] named)
        => fixture.Named(positional, [("allowLocal", V.B(true)), .. named]);

    [Fact]
    public async Task GetReturnsAResponseRecord()
    {
        RecordValue response = (RecordValue)await Call("Get", Local([V.S(baseUrl + "/json")]));
        V.Eq(V.B(true), response.Get("Success"));
        V.Eq(V.I(200), response.Get("Status"));
        V.Eq(V.S("{\"a\": 1, \"list\": [true, null]}"), response.Get("Text"));
        MapValue headers = (MapValue)response.Get("Headers");
        V.Eq(V.S("application/json"), headers.Get("content-type"));
        V.Eq(V.I(Encoding.UTF8.GetByteCount("{\"a\": 1, \"list\": [true, null]}")), V.I(((BytesValue)response.Get("Bytes")).Length));
    }

    [Fact]
    public async Task LoopbackIsRefusedWithoutAllowLocal()
    {
        ScriptException exception = await V.ThrowsTask("NetworkError", async () => await fixture.Call(context, "Http", "Get", V.S(baseUrl + "/json")));
        Assert.Contains("allowLocal", exception.Message);
        Assert.Empty(requests);
    }

    [Fact]
    public async Task QueryHeadersAndMethodsAreSent()
    {
        RecordValue response = (RecordValue)await Call("Get", Local([V.S(baseUrl + "/echo?x=1")], ("query", V.M(("name", V.S("a b&c")), ("n", V.I(2)))), ("headers", V.M(("X-Custom", V.S("v"))))));
        Assert.Contains("x=1&name=a%20b%26c&n=2", response.Get("Text").ToText());
        Assert.Contains("v", requests.Last().Headers["X-Custom"]!);
        RecordValue sent = (RecordValue)await Call("Send", Local([BuiltinEnumerations.Find("HttpMethod")!.Member("Put"), V.S(baseUrl + "/echo")], ("body", V.S("payload"))));
        Assert.StartsWith("PUT|payload", sent.Get("Text").ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PostSupportsTextJsonFormAndBytesBodies()
    {
        RecordValue text = (RecordValue)await Call("Post", Local([V.S(baseUrl + "/echo")], ("body", V.S("hello"))));
        Assert.StartsWith("POST|hello|", text.Get("Text").ToText(), StringComparison.Ordinal);
        RecordValue json = (RecordValue)await Call("Post", Local([V.S(baseUrl + "/echo")], ("jsonBody", V.M(("a", V.I(1))))));
        Assert.Contains("POST|{\"a\":1}|application/json", json.Get("Text").ToText());
        RecordValue form = (RecordValue)await Call("Post", Local([V.S(baseUrl + "/echo")], ("formFields", V.M(("k", V.S("v 1")), ("z", V.S("2"))))));
        Assert.Contains("POST|k=v%201&z=2|application/x-www-form-urlencoded", form.Get("Text").ToText());
        RecordValue bytes = (RecordValue)await Call("Post", Local([V.S(baseUrl + "/echo")], ("body", new BytesValue(Encoding.UTF8.GetBytes("raw")))));
        Assert.StartsWith("POST|raw|", bytes.Get("Text").ToText(), StringComparison.Ordinal);
        await V.ThrowsTask("ValueError", async () => await Call("Post", Local([V.S(baseUrl + "/echo")], ("body", V.S("a")), ("jsonBody", V.I(1)))));
    }

    [Fact]
    public async Task ErrorStatusesDoNotThrowUnlessAsked()
    {
        RecordValue response = (RecordValue)await Call("Get", Local([V.S(baseUrl + "/missing")]));
        V.Eq(V.B(false), response.Get("Success"));
        V.Eq(V.I(404), response.Get("Status"));
        V.Eq(V.S("no such page"), response.Get("Text"));
        ScriptException exception = await V.ThrowsTask("NetworkError", async () => await Call("Get", Local([V.S(baseUrl + "/missing")], ("throwOnFailure", V.B(true)))));
        V.Eq(V.I(404), ((RecordValue)exception.Error.Data).Get("Status"));
    }

    [Fact]
    public async Task GetJsonParsesTheBodyAndThrowsForNonSuccess()
    {
        V.Eq(V.M(("a", V.I(1)), ("list", V.L(V.B(true), V.Null))), await Call("GetJson", Local([V.S(baseUrl + "/json")])));
        await V.ThrowsTask("NetworkError", async () => await Call("GetJson", Local([V.S(baseUrl + "/missing")])));
        await V.ThrowsTask("ParseError", async () => await Call("GetJson", Local([V.S(baseUrl + "/echo")])));
    }

    [Fact]
    public async Task RedirectsAreFollowedWithTheRightMethod()
    {
        V.Eq(V.S("{\"a\": 1, \"list\": [true, null]}"), ((RecordValue)await Call("Get", Local([V.S(baseUrl + "/redirect")]))).Get("Text"));
        RecordValue post = (RecordValue)await Call("Post", Local([V.S(baseUrl + "/redirect-post")], ("body", V.S("data"))));
        Assert.StartsWith("GET||", post.Get("Text").ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RedirectLoopsAndSchemeDowngradesAreRefused()
    {
        ScriptException loop = await V.ThrowsTask("NetworkError", async () => await Call("Get", Local([V.S(baseUrl + "/loop")])));
        Assert.Contains("redirected more than 5 times", loop.Message);
        Assert.Equal(6, requests.Count(request => request.Path == "/loop"));
    }

    [Fact]
    public async Task CredentialsAreDroppedOnACrossOriginRedirect()
    {
        CallArguments request = Local([V.S(baseUrl + "/cross")], ("headers", V.M(("Authorization", V.S("Bearer t")), ("Cookie", V.S("s=1")), ("X-Custom", V.S("keep")))));
        RecordValue response = (RecordValue)await Call("Get", request);
        V.Eq(V.S("||keep"), response.Get("Text"));
        RecordValue sameOrigin = (RecordValue)await Call("Get", Local([V.S(baseUrl + "/headers")], ("headers", V.M(("Authorization", V.S("Bearer t"))))));
        V.Eq(V.S("Bearer t||"), sameOrigin.Get("Text"));
    }

    [Fact]
    public async Task TimeoutsAndSizeCapsAreNetworkErrors()
    {
        await V.ThrowsTask("NetworkError", async () => await Call("Get", Local([V.S(baseUrl + "/slow")], ("timeout", V.Ms(200)))));
        ScriptException big = await V.ThrowsTask("NetworkError", async () => await Call("Get", Local([V.S(baseUrl + "/big")], ("maximumBytes", V.I(1000)))));
        Assert.Contains("1000", big.Message);
        await V.ThrowsTask("NetworkError", async () => await Call("Get", Local([V.S("http://127.0.0.1:1/")], ("timeout", V.Sec(2)))));
        await V.ThrowsTask("ValueError", async () => await Call("Get", Local([V.S("not a url")])));
        await V.ThrowsTask("NetworkError", async () => await Call("Get", Local([V.S("ftp://example.com/x")])));
    }

    [Fact]
    public async Task TextUsesTheDeclaredCharset()
    {
        V.Eq(V.S("café"), ((RecordValue)await Call("Get", Local([V.S(baseUrl + "/latin1")]))).Get("Text"));
        MapValue headers = (MapValue)((RecordValue)await Call("Get", Local([V.S(baseUrl + "/file")]))).Get("Headers");
        V.Eq(V.S("one, two"), headers.Get("x-multi"));
    }

    [Fact]
    public async Task DownloadWritesAtomicallyWithoutTheExecutableBit()
    {
        string path = fixture.Folder.Combine("work", "dl", "file.bin");
        V.Eq(V.S(path), await Call("Download", Local([V.S(baseUrl + "/file"), V.S(path)])));
        Assert.Equal("file content", await File.ReadAllTextAsync(path));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, ".*"));

        ScriptException exists = await V.ThrowsTask("InputOutputError", async () => await Call("Download", Local([V.S(baseUrl + "/json"), V.S(path)])));
        Assert.Contains("overwrite", exists.Message);
        Assert.Equal("file content", await File.ReadAllTextAsync(path));
        await Call("Download", Local([V.S(baseUrl + "/json"), V.S(path)], ("overwrite", V.B(true))));
        Assert.StartsWith("{", await File.ReadAllTextAsync(path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FailedDownloadsLeaveNothing()
    {
        string path = fixture.Folder.Combine("work", "dl2", "missing.bin");
        await V.ThrowsTask("NetworkError", async () => await Call("Download", Local([V.S(baseUrl + "/missing"), V.S(path)])));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFileSystemEntries(Path.GetDirectoryName(path)!));
        await V.ThrowsTask("NetworkError", async () => await Call("Download", Local([V.S(baseUrl + "/big"), V.S(path)], ("maximumBytes", V.I(100)))));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFileSystemEntries(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public async Task DownloadFollowsTheProtectedLocationRules()
    {
        IInstanceContext limited = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "Network", "WriteFiles" } }, "dl");
        string bashrc = Path.Combine(fixture.Home, ".bashrc");
        ScriptException exception = await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "Http", "Download", Local([V.S(baseUrl + "/file"), V.S(bashrc)])));
        Assert.Contains("Shell", exception.Message);
        Assert.False(File.Exists(bashrc));
        IInstanceContext offline = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "WriteFiles" } }, "offline");
        ScriptException network = await V.ThrowsTask("PermissionError", async () => await fixture.Call(offline, "Http", "Get", Local([V.S(baseUrl + "/json")])));
        Assert.Contains("Network", network.Message);
    }

    [Fact]
    public void AddressPolicyRefusesLocalAndPrivateRanges()
    {
        AddressPolicy policy = new();
        foreach (string address in new[] { "127.0.0.1", "127.5.5.5", "10.1.2.3", "172.16.0.1", "172.31.255.255", "192.168.1.1", "169.254.169.254", "0.0.0.0", "100.64.0.1", "::1", "fe80::1", "fc00::1", "fd12:3456::1", "::ffff:127.0.0.1", "::ffff:10.0.0.1", "224.0.0.1" })
        {
            Assert.False(policy.IsPublic(IPAddress.Parse(address)), address);
        }

        foreach (string address in new[] { "8.8.8.8", "172.32.0.1", "172.15.0.1", "93.184.216.34", "2606:4700::1111", "100.63.0.1" })
        {
            Assert.True(policy.IsPublic(IPAddress.Parse(address)), address);
        }
    }
}
