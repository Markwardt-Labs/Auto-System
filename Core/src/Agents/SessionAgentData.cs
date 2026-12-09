namespace Markwardt.AutoSystem;

/// <summary>The stored agent of each session.</summary>
public sealed class SessionAgentData
{
    /// <summary>Gets or sets the identifier of the agent by session identifier.</summary>
    public Dictionary<string, string> Agents { get; set; } = [];
}
