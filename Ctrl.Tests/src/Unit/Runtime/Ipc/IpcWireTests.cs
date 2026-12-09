namespace Markwardt.ControlScript.Tests;

public sealed class IpcWireTests
{
    private readonly IpcWire wire = new();

    private ReadOnlyMemory<byte> Line(string text)
        => Encoding.UTF8.GetBytes(text);

    [Fact]
    public void ParsesARequest()
    {
        IpcRequest request = wire.Parse(Line("""{"jsonrpc":"2.0","id":7,"method":"list","params":{"a":1}}"""));

        Assert.Equal("list", request.Method);
        Assert.Equal(7, request.Id!.GetValue<int>());
        Assert.Equal(1, request.Parameters["a"]!.GetValue<int>());
    }

    [Fact]
    public void MissingParamsBecomeAnEmptyObject()
    {
        IpcRequest request = wire.Parse(Line("""{"jsonrpc":"2.0","id":1,"method":"list"}"""));

        Assert.Empty(request.Parameters);
    }

    [Fact]
    public void ANotificationHasNoId()
    {
        IpcRequest request = wire.Parse(Line("""{"jsonrpc":"2.0","method":"list"}"""));

        Assert.Null(request.Id);
    }

    [Fact]
    public void StringIdsAreAccepted()
    {
        IpcRequest request = wire.Parse(Line("""{"jsonrpc":"2.0","id":"abc","method":"list"}"""));

        Assert.Equal("abc", request.Id!.GetValue<string>());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{")]
    [InlineData("")]
    public void InvalidJsonIsAParseError(string text)
    {
        IpcException failure = Assert.Throws<IpcException>(() => wire.Parse(Line(text)));

        Assert.Equal(IpcErrorCode.ParseError, failure.Code);
        Assert.Equal("ParseError", failure.Kind);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("5")]
    [InlineData("\"x\"")]
    [InlineData("""{"id":1,"method":"list"}""")]
    [InlineData("""{"jsonrpc":"1.0","id":1,"method":"list"}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":5}""")]
    [InlineData("""{"jsonrpc":"2.0","id":true,"method":"list"}""")]
    [InlineData("""{"jsonrpc":"2.0","id":{},"method":"list"}""")]
    public void NonRequestsAreInvalidRequests(string text)
    {
        IpcException failure = Assert.Throws<IpcException>(() => wire.Parse(Line(text)));

        Assert.Equal(IpcErrorCode.InvalidRequest, failure.Code);
    }

    [Theory]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"list","params":[1]}""")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"list","params":"x"}""")]
    public void NonObjectParamsAreInvalidParams(string text)
    {
        IpcException failure = Assert.Throws<IpcException>(() => wire.Parse(Line(text)));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public void BuildsARequestObject()
    {
        JsonObject request = wire.Request(3, "hello", new JsonObject { ["protocol"] = 1 });

        Assert.Equal("2.0", request["jsonrpc"]!.GetValue<string>());
        Assert.Equal(3L, request["id"]!.GetValue<long>());
        Assert.Equal("hello", request["method"]!.GetValue<string>());
        Assert.Equal(1, request["params"]!["protocol"]!.GetValue<int>());
    }

    [Fact]
    public void RequestWithoutParamsGetsAnEmptyObject()
    {
        JsonObject request = wire.Request(3, "list", null);

        Assert.Empty(request["params"]!.AsObject());
    }

    [Fact]
    public void BuildsAResponse()
    {
        JsonObject response = wire.Response(JsonValue.Create(5), new JsonObject { ["ok"] = true });

        Assert.Equal(5, response["id"]!.GetValue<int>());
        Assert.True(response["result"]!["ok"]!.GetValue<bool>());
        Assert.Null(response["error"]);
    }

    [Fact]
    public void BuildsAnErrorResponseWithKind()
    {
        JsonObject response = wire.Failure(JsonValue.Create(5), new IpcException(IpcErrorCode.ApplicationError, "no", "NotFoundError"));

        Assert.Equal(-32000, response["error"]!["code"]!.GetValue<int>());
        Assert.Equal("no", response["error"]!["message"]!.GetValue<string>());
        Assert.Equal("NotFoundError", response["error"]!["data"]!["kind"]!.GetValue<string>());
    }

    [Fact]
    public void ErrorWithoutKindOrDetailsHasNoData()
    {
        JsonObject response = wire.Failure(null, new IpcException(IpcErrorCode.InternalError, "boom"));

        Assert.Null(response["error"]!["data"]);
        Assert.Null(response["id"]);
    }

    [Fact]
    public void ErrorDetailsAreCarried()
    {
        JsonObject response = wire.Failure(JsonValue.Create(1), new IpcException(IpcErrorCode.ApplicationError, "x", "ValueError") { Details = new JsonObject { ["exitCode"] = 77 } });

        Assert.Equal(77, response["error"]!["data"]!["details"]!["exitCode"]!.GetValue<int>());
    }

    [Fact]
    public void BuildsANotification()
    {
        JsonObject notification = wire.Notification("log", new JsonObject { ["a"] = 1 });

        Assert.Equal("log", notification["method"]!.GetValue<string>());
        Assert.Null(notification["id"]);
    }

    [Fact]
    public void EncodeEndsWithOneNewlineAndHasNoOthers()
    {
        ReadOnlyMemory<byte> bytes = wire.Encode(new JsonObject { ["text"] = "a\nb" });
        string text = Encoding.UTF8.GetString(bytes.Span);

        Assert.EndsWith("\n", text);
        Assert.Single(text, character => character == '\n');
    }

    [Fact]
    public void EncodeKeepsNonAsciiReadable()
    {
        string text = Encoding.UTF8.GetString(wire.Encode(new JsonObject { ["text"] = "héllo" }).Span);

        Assert.Contains("héllo", text);
    }

    [Fact]
    public void ErrorRoundTripsThroughToException()
    {
        JsonObject response = wire.Failure(JsonValue.Create(1), new IpcException(IpcErrorCode.MethodNotFound, "gone", "UnsupportedError"));

        IpcException failure = wire.ToException(response["error"]);

        Assert.Equal(IpcErrorCode.MethodNotFound, failure.Code);
        Assert.Equal("gone", failure.Message);
        Assert.Equal("UnsupportedError", failure.Kind);
    }

    [Fact]
    public void ToExceptionToleratesMalformedErrors()
    {
        IpcException failure = wire.ToException(null);

        Assert.Equal(IpcErrorCode.InternalError, failure.Code);
        Assert.False(string.IsNullOrEmpty(failure.Message));
    }

    [Fact]
    public void ToExceptionMapsUnknownCodesToApplicationError()
    {
        IpcException failure = wire.ToException(new JsonObject { ["code"] = 12, ["message"] = "m" });

        Assert.Equal(IpcErrorCode.ApplicationError, failure.Code);
    }

    [Fact]
    public void ParseMessageAcceptsResponses()
    {
        JsonObject message = wire.ParseMessage(Line("""{"jsonrpc":"2.0","id":1,"result":{}}"""));

        Assert.NotNull(message["result"]);
    }

    [Fact]
    public void ParseMessageRejectsArrays()
        => Assert.Throws<IpcException>(() => wire.ParseMessage(Line("[]")));
}
