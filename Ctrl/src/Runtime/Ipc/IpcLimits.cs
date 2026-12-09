namespace Markwardt.ControlScript;

/// <summary>
/// The protocol version and the size limits of the local protocol.
/// </summary>
internal sealed record IpcLimits
{
    /// <summary>
    /// Gets the version of the protocol that a <c>hello</c> must match.
    /// </summary>
    public int ProtocolVersion { get; init; } = 1;

    /// <summary>
    /// Gets the longest accepted message in bytes, newline excluded.
    /// </summary>
    public int MaximumMessageBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>
    /// Gets the number of connections served at once.
    /// </summary>
    public int MaximumConnections { get; init; } = 32;
}
