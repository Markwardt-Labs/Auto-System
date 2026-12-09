namespace Markwardt.ControlScript;

/// <summary>
/// One thing that happened in an agent session, in the shape the <c>Sessions</c> namespace hands to scripts.
/// </summary>
internal sealed record AgentEvent
{
    /// <summary>
    /// Gets the identifier of the session.
    /// </summary>
    public required string Session { get; init; }

    /// <summary>
    /// Gets the kind: <c>delta</c>, <c>message</c>, <c>input</c>, <c>toolCall</c>, <c>toolResult</c>, <c>failure</c>, <c>state</c> or <c>interrupted</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the text of a delta, message, input or failure, or the one-line description of a tool call.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// Gets the identifier that pairs a tool call with its result.
    /// </summary>
    public string? Id { get; init; }

    /// <summary>
    /// Gets the name of the tool a call names.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the raw input of a tool call.
    /// </summary>
    public string? Input { get; init; }

    /// <summary>
    /// Gets the output of a tool result.
    /// </summary>
    public string? Output { get; init; }

    /// <summary>
    /// Gets a value indicating whether a tool result is an error.
    /// </summary>
    public bool IsError { get; init; }

    /// <summary>
    /// Gets a value indicating whether the agent is working, for a <c>state</c> event.
    /// </summary>
    public bool Working { get; init; }
}
