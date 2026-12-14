namespace Markwardt.AutoSystem.Service;

/// <summary>How a turn that was waited for ended.</summary>
internal sealed record TurnOutcome
{
    /// <summary>Gets a value indicating whether the agent's work failed or the connection to it was lost.</summary>
    public required bool Failed { get; init; }

    /// <summary>Gets the replies and failures, in order.</summary>
    public required string Reply { get; init; }

    /// <summary>Gets a value indicating whether the agent asked the user something.</summary>
    public bool Asked { get; init; }
}
