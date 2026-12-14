namespace Markwardt.AutoSystem.Remote;

/// <summary>An answer to a request of a phone.</summary>
internal sealed record RemoteReply
{
    /// <summary>Gets the HTTP status.</summary>
    public required int Status { get; init; }

    /// <summary>Gets the content.</summary>
    public required JsonNode Body { get; init; }
}

/// <summary>What a paired phone can do: see the sessions and questions, say something, answer and stop.</summary>
internal interface IRemoteApi
{
    /// <summary>Handles one request.</summary>
    /// <param name="method"><c>GET</c> or <c>POST</c>.</param>
    /// <param name="path">The path after <c>/api/</c>.</param>
    /// <param name="token">The token of the device, or null.</param>
    /// <param name="body">The content sent, or null.</param>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>The reply.</returns>
    Task<RemoteReply> Handle(string method, string path, string? token, JsonObject? body, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="pairing">Which devices may ask.</param>
/// <param name="agents">The agent service.</param>
internal sealed class RemoteApi(IPairing pairing, IAgentService agents) : IRemoteApi
{
    /// <inheritdoc />
    public async Task<RemoteReply> Handle(string method, string path, string? token, JsonObject? body, CancellationToken cancellation = default)
    {
        string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        try
        {
            if (method == "POST" && parts is ["pair"])
            {
                return await pairing.Pair(Text(body, "code"), Text(body, "name"), cancellation) is string issued
                    ? Ok(new JsonObject { ["token"] = issued })
                    : Error(403, "The code is wrong or no longer valid. Make a new one on the computer.");
            }

            if (token is null || !await pairing.Allows(token, cancellation))
            {
                return Error(401, "This device is not paired.");
            }

            switch (method, parts)
            {
                case ("GET", ["state"]):
                    return await State(cancellation);
                case ("GET", ["sessions", string id]):
                    return await History(id, cancellation);
                case ("POST", ["sessions"]):
                    string created = await agents.Create(cancellation: cancellation);
                    string text = Text(body, "text");
                    await agents.Rename(created, text.Length > 40 ? text[..40] + "..." : text, cancellation);
                    await agents.Send(created, text, "The user sent this from their phone.", cancellation: cancellation);
                    return Ok(new JsonObject { ["id"] = created });
                case ("POST", ["sessions", string id, "send"]):
                    await agents.Send(id, Text(body, "text"), "The user sent this from their phone.", cancellation: cancellation);
                    return Ok([]);
                case ("POST", ["sessions", string id, "stop"]):
                    await agents.Interrupt(id, cancellation);
                    return Ok([]);
                case ("POST", ["questions", string number]) when int.TryParse(number, out int question):
                    return await agents.Answer(question, Text(body, "answer"), cancellation) ? Ok([]) : Error(404, "That question is no longer waiting.");
                default:
                    return Error(404, "There is nothing here.");
            }
        }
        catch (ArgumentException exception)
        {
            return Error(400, exception.Message);
        }
        catch (AgentServiceException exception)
        {
            return Error(409, exception.Message);
        }
        catch (IOException)
        {
            return Error(503, "The agent service cannot be reached.");
        }
    }

    private async Task<RemoteReply> State(CancellationToken cancellation = default)
    {
        JsonArray sessions = [.. (await agents.List(cancellation)).Where(session => session.CompletedAt is null).Take(30).Select(session => (JsonNode)new JsonObject
        {
            ["id"] = session.Id,
            ["name"] = session.Name ?? "Task",
            ["working"] = session.Working,
            ["step"] = session.Step,
        })];
        JsonArray questions = [.. (await agents.Questions(cancellation)).Select(question => (JsonNode)new JsonObject { ["id"] = question.Id, ["text"] = question.Text })];
        return Ok(new JsonObject { ["sessions"] = sessions, ["questions"] = questions });
    }

    private async Task<RemoteReply> History(string id, CancellationToken cancellation = default)
    {
        await agents.Open(id, cancellation);
        JsonArray entries = [.. (await agents.History(id, 40, cancellation))
            .Where(entry => entry.Kind is "input" or "message" or "failure")
            .Select(entry => (JsonNode)new JsonObject { ["kind"] = entry.Kind, ["text"] = entry.Text })];
        return Ok(new JsonObject { ["entries"] = entries });
    }

    private string Text(JsonObject? body, string name)
        => body?[name] is JsonValue value && value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text) && text.Length <= 20_000
            ? text
            : throw new ArgumentException($"A '{name}' is needed.");

    private RemoteReply Ok(JsonObject body)
        => new() { Status = 200, Body = body };

    private RemoteReply Error(int status, string message)
        => new() { Status = status, Body = new JsonObject { ["error"] = message } };
}
