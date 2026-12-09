namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class HttpLibraryTests
{
    public HttpLibraryTests()
    {
        registry = host.Registry(new HttpLibrary(host.Accessor, fetcher.Object, new JsonFormat()));
        context = host.Context();
        Respond(200, "body");
    }

    private readonly UnitHost host = new();
    private readonly Mock<IHttpFetcher> fetcher = new();
    private readonly IBuiltinRegistry registry;
    private readonly IInstanceContext context;
    private HttpRequestSpec? captured;

    private void Respond(int status, string body, params (string Name, string Value)[] headers)
        => fetcher.Setup(item => item.Send(It.IsAny<HttpRequestSpec>(), It.IsAny<Func<int, Stream?>?>(), It.IsAny<CancellationToken>()))
            .Callback<HttpRequestSpec, Func<int, Stream?>?, CancellationToken>((spec, _, _) => captured = spec)
            .ReturnsAsync(new HttpResult { Status = status, Headers = headers.ToDictionary(pair => pair.Name, pair => pair.Value), Body = Encoding.UTF8.GetBytes(body) });

    private Task<ScriptValue> Call(string name, ScriptValue[] positional, params (string Name, ScriptValue Value)[] named)
        => host.Call(registry, context, "Http", name, host.Named(positional, named));

    [Fact]
    public async Task GetBuildsTheRequestAndReturnsAResponseRecord()
    {
        RecordValue response = (RecordValue)await Call("Get", [V.S("https://example.com/path?x=1")], ("query", V.M(("q", V.S("a b")))), ("headers", V.M(("Accept", V.S("text/plain")))), ("timeout", V.Sec(5)), ("allowLocal", V.B(true)), ("maximumBytes", V.I(100)));
        HttpRequestSpec spec = captured!;
        Assert.Equal("GET", spec.Method);
        Assert.Equal("https://example.com/path?x=1&q=a%20b", spec.Url.AbsoluteUri);
        Assert.Equal("text/plain", spec.Headers["Accept"]);
        Assert.Equal(TimeSpan.FromSeconds(5), spec.Timeout);
        Assert.True(spec.AllowLocal);
        Assert.Equal(100, spec.MaximumBytes);
        Assert.Null(spec.Body);
        V.Eq(V.B(true), response.Get("Success"));
        V.Eq(V.S("body"), response.Get("Text"));
        await Call("Get", [V.S("https://example.com")]);
        Assert.Equal(TimeSpan.FromSeconds(30), captured!.Timeout);
        Assert.False(captured.AllowLocal);
        Assert.Equal(64_000_000, captured.MaximumBytes);
    }

    [Fact]
    public async Task ResponseHeadersBecomeAMapAndStatusDecidesSuccess()
    {
        Respond(404, "gone", ("content-type", "text/plain"));
        RecordValue response = (RecordValue)await Call("Get", [V.S("https://example.com")]);
        V.Eq(V.B(false), response.Get("Success"));
        V.Eq(V.I(404), response.Get("Status"));
        V.Eq(V.M(("content-type", V.S("text/plain"))), response.Get("Headers"));
        ScriptException exception = await V.ThrowsTask("NetworkError", async () => await Call("Get", [V.S("https://example.com")], ("throwOnFailure", V.B(true))));
        V.Eq(V.I(404), ((RecordValue)exception.Error.Data).Get("Status"));
        await V.ThrowsTask("NetworkError", async () => await Call("GetJson", [V.S("https://example.com")]));
    }

    [Fact]
    public async Task PostEncodesJsonFormAndTextBodies()
    {
        await Call("Post", [V.S("https://example.com")], ("jsonBody", V.M(("a", V.L(V.I(1))))));
        Assert.Equal("POST", captured!.Method);
        Assert.Equal("application/json", captured.ContentType);
        Assert.Equal("{\"a\":[1]}", Encoding.UTF8.GetString(captured.Body!.Value.Span));
        await Call("Post", [V.S("https://example.com")], ("jsonBody", V.Null));
        Assert.Equal("null", Encoding.UTF8.GetString(captured!.Body!.Value.Span));
        await Call("Post", [V.S("https://example.com")], ("formFields", V.M(("a", V.S("b c")), ("d", V.I(1)))));
        Assert.Equal("application/x-www-form-urlencoded", captured!.ContentType);
        Assert.Equal("a=b%20c&d=1", Encoding.UTF8.GetString(captured.Body!.Value.Span));
        await Call("Post", [V.S("https://example.com"), V.S("text")]);
        Assert.Null(captured!.ContentType);
        Assert.Equal("text", Encoding.UTF8.GetString(captured.Body!.Value.Span));
        await Call("Post", [V.S("https://example.com")]);
        Assert.Null(captured!.Body);
        await V.ThrowsTask("ValueError", async () => await Call("Post", [V.S("https://example.com"), V.S("a")], ("formFields", V.M())));
        await V.ThrowsTask("TypeError", async () => await Call("Post", [V.S("https://example.com"), V.I(1)]));
    }

    [Theory]
    [InlineData("Get", "GET")]
    [InlineData("Post", "POST")]
    [InlineData("Put", "PUT")]
    [InlineData("Patch", "PATCH")]
    [InlineData("Delete", "DELETE")]
    [InlineData("Head", "HEAD")]
    public async Task SendUsesTheMethodMember(string member, string expected)
    {
        await Call("Send", [BuiltinEnumerations.Find("HttpMethod")!.Member(member), V.S("https://example.com")]);
        Assert.Equal(expected, captured!.Method);
    }

    [Fact]
    public async Task GetJsonParsesTheBody()
    {
        Respond(200, "{\"a\": [1, 2]}");
        V.Eq(V.M(("a", V.Ints(1, 2))), await Call("GetJson", [V.S("https://example.com")]));
        Respond(200, "not json");
        await V.ThrowsTask("ParseError", async () => await Call("GetJson", [V.S("https://example.com")]));
    }

    [Fact]
    public async Task InvalidUrlsAndMissingNetworkPermissionNeverReachTheFetcher()
    {
        await V.ThrowsTask("ValueError", async () => await Call("Get", [V.S("relative/path")]));
        IInstanceContext offline = host.Context(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles") });
        foreach (string name in new[] { "Get", "Post", "GetJson" })
        {
            await V.ThrowsTask("PermissionError", async () => await host.Call(registry, offline, "Http", name, V.S("https://example.com")));
        }

        await V.ThrowsTask("PermissionError", async () => await host.Call(registry, offline, "Http", "Send", BuiltinEnumerations.Find("HttpMethod")!.Member("Get"), V.S("https://example.com")));
        await V.ThrowsTask("PermissionError", async () => await host.Call(registry, offline, "Http", "Download", V.S("https://example.com"), V.S("/work/x")));
        fetcher.Verify(item => item.Send(It.IsAny<HttpRequestSpec>(), It.IsAny<Func<int, Stream?>?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DownloadChecksWritePermissionsBeforeFetching()
    {
        IInstanceContext networkOnly = host.Context(new PermissionGrant { Permissions = UnitHost.Set("Network") });
        ScriptException exception = await V.ThrowsTask("PermissionError", async () => await host.Call(registry, networkOnly, "Http", "Download", V.S("https://example.com"), V.S("/work/x")));
        Assert.Contains("WriteFiles", exception.Message);
        fetcher.Verify(item => item.Send(It.IsAny<HttpRequestSpec>(), It.IsAny<Func<int, Stream?>?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void ResultTextUsesTheCharsetAndDefaultsToUtf8()
    {
        HttpResult latin = new() { Status = 200, Headers = new Dictionary<string, string> { ["content-type"] = "text/html; charset=\"iso-8859-1\"" }, Body = Encoding.Latin1.GetBytes("é") };
        Assert.Equal("é", latin.Text());
        HttpResult unknown = new() { Status = 200, Headers = new Dictionary<string, string> { ["content-type"] = "text/html; charset=nonsense-1" }, Body = Encoding.UTF8.GetBytes("é") };
        Assert.Equal("é", unknown.Text());
        Assert.True(new HttpResult { Status = 299, Headers = new Dictionary<string, string>() }.Success);
        Assert.False(new HttpResult { Status = 300, Headers = new Dictionary<string, string>() }.Success);
    }
}
