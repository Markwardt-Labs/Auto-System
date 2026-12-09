namespace Markwardt.AutoSystem;

/// <summary>Lists the models a provider offers, with the settings of each.</summary>
public interface IAgentModels
{
    /// <summary>Lists the models of a provider as its tool offers them for the account, and for a provider that downloads its models those that can be downloaded too. Nothing is listed for a tool that is not installed.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<PromptModel>> List(IAgentProvider provider, CancellationToken cancellation = default);

    /// <summary>Gives the values a model's settings start with: what the provider prefers where the model accepts it, otherwise the default the tool names.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="model">The model.</param>
    IReadOnlyDictionary<string, string> DefaultSettings(IAgentProvider provider, PromptModel model);
}

/// <inheritdoc />
public sealed class AgentModels(IAgentCredentials credentials) : IAgentModels
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<PromptModel>> List(IAgentProvider provider, CancellationToken cancellation = default)
    {
        List<PromptModel> models = [];
        if (await provider.IsInstalled(cancellation))
        {
            models.AddRange(await provider.CreateProvider().GetModels(await credentials.GetApiKey(provider.Id, cancellation), cancellation));
        }

        models.AddRange(provider.DownloadableModels.Where(download => models.All(model => model.Id != download.Id)));
        return models;
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> DefaultSettings(IAgentProvider provider, PromptModel model)
        => (model.Settings ?? []).ToDictionary(setting => setting.Id, setting => provider.PreferredSettings.TryGetValue(setting.Id, out string? preferred) && setting.Accepts(preferred) ? preferred : setting.Default);
}
