namespace Markwardt.ControlScript;

/// <summary>
/// The declaration of a <c>service</c> entity.
/// </summary>
internal sealed record ServiceOptions
{
    /// <summary>
    /// Gets the service name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets whether a service that ends by throwing is restarted (<c>restart</c>); otherwise the error is logged and the service stays stopped.
    /// </summary>
    public bool Restarts { get; init; }

    /// <summary>
    /// Gets the wait before a restart, one second unless the declaration says otherwise.
    /// </summary>
    public TimeSpan RestartDelay { get; init; } = TimeSpan.FromSeconds(1);
}
