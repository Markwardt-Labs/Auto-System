namespace Markwardt.AutoSystem;

/// <summary>The stored state of agent sessions.</summary>
public sealed class SessionStateData
{
    /// <summary>Gets or sets when each completed session was completed, by session identifier.</summary>
    public Dictionary<string, DateTimeOffset> Completed { get; set; } = [];
}
