namespace Markwardt.ControlScript;

/// <summary>
/// One decoded request or notification.
/// </summary>
internal sealed record IpcRequest
{
    /// <summary>
    /// Gets the method name.
    /// </summary>
    public required string Method { get; init; }

    /// <summary>
    /// Gets the named parameters, an empty object when none were sent.
    /// </summary>
    public required JsonObject Parameters { get; init; }

    /// <summary>
    /// Gets the request id, or null for a notification.
    /// </summary>
    public JsonNode? Id { get; init; }
}
