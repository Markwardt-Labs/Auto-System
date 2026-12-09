namespace Markwardt.AutoSystem;

/// <summary>The stored agents of this machine and which one is the default.</summary>
public sealed class AgentRoster
{
    /// <summary>Gets or sets the agents.</summary>
    public List<AgentEntry> Agents { get; set; } = [];

    /// <summary>Gets or sets the identifier of the default agent.</summary>
    public string? DefaultId { get; set; }
}
