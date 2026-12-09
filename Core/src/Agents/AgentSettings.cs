namespace Markwardt.AutoSystem;

/// <summary>The credentials the user gave the providers.</summary>
public sealed class AgentSettings
{
    /// <summary>Gets or sets the API key by provider identifier, for the providers the user signs in to with a key instead of a subscription.</summary>
    public Dictionary<string, string> ApiKeys { get; set; } = [];
}
