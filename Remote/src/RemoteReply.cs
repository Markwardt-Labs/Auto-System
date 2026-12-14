namespace Markwardt.AutoSystem.Remote;

/// <summary>An answer to a request of a phone.</summary>
internal sealed record RemoteReply
{
    /// <summary>Gets the HTTP status.</summary>
    public required int Status { get; init; }

    /// <summary>Gets the content.</summary>
    public required JsonNode Body { get; init; }
}
