namespace Markwardt.ControlScript;

/// <summary>
/// A failure of a protocol request, carried as a JSON-RPC error object with a language error kind in <c>data.kind</c>.
/// </summary>
/// <param name="code">The JSON-RPC error code.</param>
/// <param name="message">The message.</param>
/// <param name="kind">A member name of the language's <c>ErrorKind</c>, or null.</param>
internal sealed class IpcException(IpcErrorCode code, string message, string? kind = null) : Exception(message)
{
    /// <summary>
    /// Gets the JSON-RPC error code.
    /// </summary>
    public IpcErrorCode Code { get; } = code;

    /// <summary>
    /// Gets the language error kind, or null.
    /// </summary>
    public string? Kind { get; } = kind;

    /// <summary>
    /// Gets a value indicating whether the failure happened in the connection to the runtime rather than in serving a request.
    /// </summary>
    public bool Transport { get; init; }

    /// <summary>
    /// Gets extra structured data of the error, such as diagnostics.
    /// </summary>
    public JsonNode? Details { get; init; }
}
