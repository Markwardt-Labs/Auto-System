namespace Markwardt.AutoSystem;

/// <summary>A stored session as a list shows it.</summary>
public sealed record SessionSummary
{
    /// <summary>Gets the session identifier.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the name the user gave it, or null.</summary>
    public string? Name { get; init; }

    /// <summary>Gets when it was created, or null when that is not known.</summary>
    public DateTimeOffset? Created { get; init; }

    /// <summary>Gets a value indicating whether the agent's tool has a conversation for it.</summary>
    public bool IsStarted { get; init; }

    /// <summary>Gets when it was completed, or null when it is not completed.</summary>
    public DateTimeOffset? CompletedAt { get; init; }

    /// <summary>Gets a value indicating whether its agent is working.</summary>
    public bool Working { get; init; }

    /// <summary>Gets what its agent is doing right now, or null.</summary>
    public string? Step { get; init; }
}
