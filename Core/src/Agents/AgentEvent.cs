namespace Markwardt.AutoSystem;

/// <summary>One thing that happened in an agent session.</summary>
public sealed record AgentEvent
{
    /// <summary>Gets the identifier of the session, empty for an event about the service itself.</summary>
    public required string Session { get; init; }

    /// <summary>Gets the kind: <c>delta</c>, <c>message</c>, <c>input</c>, <c>toolCall</c>, <c>toolResult</c>, <c>failure</c>, <c>state</c>, <c>interrupted</c>, <c>escalated</c>, <c>resumed</c> or <c>reconnected</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>Gets the text of a delta, message, input or failure, or the one-line description of a tool call.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the identifier that pairs a tool call with its result.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the name of the tool a call names.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the raw input of a tool call.</summary>
    public string? Input { get; init; }

    /// <summary>Gets the output of a tool result.</summary>
    public string? Output { get; init; }

    /// <summary>Gets a value indicating whether a tool result is an error.</summary>
    public bool IsError { get; init; }

    /// <summary>Gets a value indicating whether the agent is working, for a <c>state</c> event.</summary>
    public bool Working { get; init; }

    /// <summary>Gets why a <c>failure</c> happened when the user can do something about it: <c>signin</c>, <c>limit</c> or <c>offline</c>.</summary>
    public string? Reason { get; init; }
}
