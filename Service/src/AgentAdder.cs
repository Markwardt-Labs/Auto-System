namespace Markwardt.AutoSystem.Service;

/// <summary>Sets up an agent without any user interface, for automated installs and benchmarks.</summary>
internal interface IAgentAdder
{
    /// <summary>Installs a provider's tool, stores its API key and adds an agent on it, which becomes the default.</summary>
    /// <param name="providerId">The provider.</param>
    /// <param name="modelId">The model, or null for the provider's default.</param>
    /// <param name="apiKey">The API key, or null when there is none.</param>
    /// <param name="onLine">Receives progress lines.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <exception cref="AgentServiceException">It could not be set up.</exception>
    Task<AgentEntry> Add(string providerId, string? modelId, string? apiKey, Action<string> onLine, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class AgentAdder(IAgentProviders providers, IAgentCredentials credentials, IAgentStore agents) : IAgentAdder
{
    /// <inheritdoc />
    public async Task<AgentEntry> Add(string providerId, string? modelId, string? apiKey, Action<string> onLine, CancellationToken cancellation = default)
    {
        IAgentProvider provider = providers.Find(providerId) ?? throw new AgentServiceException($"There is no provider '{providerId}'. There are: {string.Join(", ", providers.All.Select(known => known.Id))}.");
        if (!await provider.IsInstalled(cancellation) && !await provider.Install(onLine, cancellation))
        {
            throw new AgentServiceException($"{provider.DisplayName} could not be installed.");
        }

        // A local provider has no model until one is downloaded.
        string? wanted = modelId ?? (provider.DownloadableModels.Count > 0 ? provider.DefaultModel : null);
        if (wanted is not null && !await provider.PrepareModel(wanted, onLine, cancellation))
        {
            throw new AgentServiceException($"The model {wanted} could not be downloaded.");
        }

        if (!string.IsNullOrEmpty(apiKey) && await credentials.SaveApiKey(provider, apiKey, cancellation) is string wrong)
        {
            throw new AgentServiceException(wrong);
        }

        AgentEntry agent = new() { Id = Guid.NewGuid().ToString("N"), Name = provider.DisplayName, ProviderId = provider.Id, ModelId = modelId };
        await agents.Save(agent, cancellation);
        await agents.SetDefault(agent.Id, cancellation);
        return agent;
    }
}
