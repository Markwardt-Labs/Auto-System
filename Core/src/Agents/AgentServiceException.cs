namespace Markwardt.AutoSystem;

/// <summary>The agent service refused a call or cannot be reached.</summary>
/// <param name="message">What went wrong.</param>
public sealed class AgentServiceException(string message) : Exception(message)
{
    /// <summary>Gets a value indicating whether what the call named does not exist.</summary>
    public bool NotFound { get; init; }

    /// <summary>Gets a value indicating whether the call did not get an answer because the service could not be reached.</summary>
    public bool Disconnected { get; init; }
}
