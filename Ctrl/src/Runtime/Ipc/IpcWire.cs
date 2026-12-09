namespace Markwardt.ControlScript;

/// <summary>
/// Encodes and decodes the JSON-RPC 2.0 messages of the local protocol, one per line.
/// </summary>
internal interface IIpcWire
{
    /// <summary>
    /// Decodes a request or notification line.
    /// </summary>
    /// <param name="line">The line without its newline.</param>
    /// <returns>The request.</returns>
    /// <exception cref="IpcException">The line is not a valid request.</exception>
    IpcRequest Parse(ReadOnlyMemory<byte> line);

    /// <summary>
    /// Decodes a line sent by the runtime, a response or a notification.
    /// </summary>
    /// <param name="line">The line without its newline.</param>
    /// <returns>The message object.</returns>
    /// <exception cref="IpcException">The line is not a JSON object.</exception>
    JsonObject ParseMessage(ReadOnlyMemory<byte> line);

    /// <summary>
    /// Builds a request object.
    /// </summary>
    /// <param name="id">The request id.</param>
    /// <param name="method">The method.</param>
    /// <param name="parameters">The named parameters.</param>
    /// <returns>The message.</returns>
    JsonObject Request(long id, string method, JsonObject? parameters);

    /// <summary>
    /// Builds a success response.
    /// </summary>
    /// <param name="id">The request id.</param>
    /// <param name="result">The result.</param>
    /// <returns>The message.</returns>
    JsonObject Response(JsonNode? id, JsonNode? result);

    /// <summary>
    /// Builds an error response.
    /// </summary>
    /// <param name="id">The request id, or null when it could not be read.</param>
    /// <param name="failure">The failure.</param>
    /// <returns>The message.</returns>
    JsonObject Failure(JsonNode? id, IpcException failure);

    /// <summary>
    /// Builds a notification.
    /// </summary>
    /// <param name="method">The notification method.</param>
    /// <param name="parameters">The parameters.</param>
    /// <returns>The message.</returns>
    JsonObject Notification(string method, JsonNode? parameters);

    /// <summary>
    /// Serializes a message to one line, newline included.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The bytes to write.</returns>
    ReadOnlyMemory<byte> Encode(JsonNode message);

    /// <summary>
    /// Converts an error response object back to an exception.
    /// </summary>
    /// <param name="error">The <c>error</c> member of a response.</param>
    /// <returns>The exception.</returns>
    IpcException ToException(JsonNode? error);
}

/// <inheritdoc />
internal sealed class IpcWire : IIpcWire
{
    private readonly JsonSerializerOptions options = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc />
    public IpcRequest Parse(ReadOnlyMemory<byte> line)
    {
        JsonObject message = ParseMessage(line);
        if (message["jsonrpc"]?.GetValueKind() != JsonValueKind.String || message["jsonrpc"]!.GetValue<string>() != "2.0")
        {
            throw new IpcException(IpcErrorCode.InvalidRequest, "The message is not a JSON-RPC 2.0 request", "ValueError");
        }

        if (message["method"] is not JsonValue methodValue || methodValue.GetValueKind() != JsonValueKind.String)
        {
            throw new IpcException(IpcErrorCode.InvalidRequest, "The request has no method", "ValueError");
        }

        JsonNode? id = message["id"];
        if (id is not null && id.GetValueKind() is not (JsonValueKind.String or JsonValueKind.Number))
        {
            throw new IpcException(IpcErrorCode.InvalidRequest, "The request id must be a string or a number", "ValueError");
        }

        JsonObject parameters = message["params"] switch
        {
            null => [],
            JsonObject given => given,
            _ => throw new IpcException(IpcErrorCode.InvalidParams, "The parameters must be an object", "ValueError"),
        };
        return new() { Method = methodValue.GetValue<string>(), Parameters = parameters, Id = id?.DeepClone() };
    }

    /// <inheritdoc />
    public JsonObject ParseMessage(ReadOnlyMemory<byte> line)
    {
        try
        {
            return JsonNode.Parse(line.Span) as JsonObject ?? throw new IpcException(IpcErrorCode.InvalidRequest, "The message is not a JSON object", "ValueError");
        }
        catch (JsonException exception)
        {
            throw new IpcException(IpcErrorCode.ParseError, $"The message is not valid JSON: {exception.Message}", "ParseError");
        }
    }

    /// <inheritdoc />
    public JsonObject Request(long id, string method, JsonObject? parameters)
        => new() { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters ?? [] };

    /// <inheritdoc />
    public JsonObject Response(JsonNode? id, JsonNode? result)
        => new() { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["result"] = result };

    /// <inheritdoc />
    public JsonObject Failure(JsonNode? id, IpcException failure)
    {
        JsonObject data = [];
        if (failure.Kind is not null)
        {
            data["kind"] = failure.Kind;
        }

        if (failure.Details is not null)
        {
            data["details"] = failure.Details.DeepClone();
        }

        JsonObject error = new() { ["code"] = (int)failure.Code, ["message"] = failure.Message };
        if (data.Count > 0)
        {
            error["data"] = data;
        }

        return new() { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["error"] = error };
    }

    /// <inheritdoc />
    public JsonObject Notification(string method, JsonNode? parameters)
        => new() { ["jsonrpc"] = "2.0", ["method"] = method, ["params"] = parameters };

    /// <inheritdoc />
    public ReadOnlyMemory<byte> Encode(JsonNode message)
    {
        byte[] body = Encoding.UTF8.GetBytes(message.ToJsonString(options));
        byte[] line = new byte[body.Length + 1];
        body.CopyTo(line, 0);
        line[^1] = (byte)'\n';
        return line;
    }

    /// <inheritdoc />
    public IpcException ToException(JsonNode? error)
    {
        int code = error?["code"]?.GetValueKind() == JsonValueKind.Number ? error["code"]!.GetValue<int>() : (int)IpcErrorCode.InternalError;
        string message = error?["message"]?.GetValueKind() == JsonValueKind.String ? error["message"]!.GetValue<string>() : "The runtime reported an error";
        string? kind = error?["data"]?["kind"]?.GetValueKind() == JsonValueKind.String ? error["data"]!["kind"]!.GetValue<string>() : null;
        return new IpcException(Enum.IsDefined((IpcErrorCode)code) ? (IpcErrorCode)code : IpcErrorCode.ApplicationError, message, kind) { Details = error?["data"]?["details"]?.DeepClone() };
    }
}
