namespace Markwardt.ControlScript;

/// <summary>
/// A method call to send to a service.
/// </summary>
internal sealed record DbusCall
{
    /// <summary>
    /// Gets the service name the call is addressed to.
    /// </summary>
    public required string Destination { get; init; }

    /// <summary>
    /// Gets the object path.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the interface.
    /// </summary>
    public required string Interface { get; init; }

    /// <summary>
    /// Gets the method name.
    /// </summary>
    public required string Member { get; init; }

    /// <summary>
    /// Gets the typed arguments.
    /// </summary>
    public IReadOnlyList<DbusValue> Arguments { get; init; } = [];

    /// <summary>
    /// Gets how long to wait for the reply.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(25);
}
