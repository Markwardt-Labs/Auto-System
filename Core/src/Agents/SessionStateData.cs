namespace Markwardt.AutoSystem;

/// <summary>The stored state of agent sessions.</summary>
public sealed class SessionStateData
{
    /// <summary>Gets or sets when each completed session was completed, by session identifier.</summary>
    public Dictionary<string, DateTimeOffset> Completed { get; set; } = [];

    /// <summary>Gets or sets the sessions that run at high effort because their work is large.</summary>
    public HashSet<string> Escalated { get; set; } = [];

    /// <summary>Gets or sets the session that was started ahead of the next request and has not been used yet.</summary>
    public string? Spare { get; set; }
}
