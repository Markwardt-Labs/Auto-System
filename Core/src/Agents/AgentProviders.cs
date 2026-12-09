namespace Markwardt.AutoSystem;

/// <summary>The providers an agent can run on.</summary>
public interface IAgentProviders
{
    /// <summary>Gets the available providers.</summary>
    IReadOnlyList<IAgentProvider> All { get; }

    /// <summary>Finds a provider by identifier.</summary>
    /// <param name="id">The identifier.</param>
    IAgentProvider? Find(string? id);
}

/// <inheritdoc />
public sealed class AgentProviders(IEnumerable<IAgentProvider> providers) : IAgentProviders
{
    /// <inheritdoc />
    public IReadOnlyList<IAgentProvider> All { get; } = [.. providers];

    /// <inheritdoc />
    public IAgentProvider? Find(string? id)
        => All.FirstOrDefault(provider => string.Equals(provider.Id, id, StringComparison.Ordinal));
}
