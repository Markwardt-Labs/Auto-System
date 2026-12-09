namespace Markwardt.AutoSystem;

/// <summary>An agent of this machine: a name that maps to a provider, a model of it and the values of the model's settings.</summary>
public sealed record AgentEntry
{
    /// <summary>Gets the stable identifier, which stays the same when the agent is renamed or reconfigured.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the name the user gave the agent.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the identifier of the provider the agent runs on.</summary>
    public required string ProviderId { get; init; }

    /// <summary>Gets the identifier of the model, or null for the provider's default model.</summary>
    public string? ModelId { get; init; }

    /// <summary>Gets the values of the model's settings by setting identifier; a setting that is not in it has its default.</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();
}
