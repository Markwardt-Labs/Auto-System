namespace Markwardt.ControlScript;

/// <summary>
/// A Unix socket endpoint of a bus.
/// </summary>
internal sealed record DbusEndpoint
{
    /// <summary>
    /// Gets the socket path, or the abstract name when <see cref="IsAbstract"/> is true.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets whether the name lives in the abstract socket namespace.
    /// </summary>
    public bool IsAbstract { get; init; }
}
