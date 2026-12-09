namespace Markwardt.AutoSystem;

/// <summary>How the user is signed in to the providers: with a subscription the tool keeps itself, or with an API key kept here.</summary>
public interface IAgentCredentials
{
    /// <summary>Gets the API key the user gave a provider, or null when there is none.</summary>
    /// <param name="providerId">The provider identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string?> GetApiKey(string providerId, CancellationToken cancellation = default);

    /// <summary>Tells whether a provider is ready to run: it needs no sign-in, has an API key, or its tool is signed in.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> IsSignedIn(IAgentProvider provider, CancellationToken cancellation = default);

    /// <summary>Tries an API key with the provider's tool and keeps it when it works.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="apiKey">The key.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>Null when the key works, otherwise what is wrong with it.</returns>
    Task<string?> SaveApiKey(IAgentProvider provider, string apiKey, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class AgentCredentials(IAgentSettingsStore store) : IAgentCredentials
{
    /// <inheritdoc />
    public async Task<string?> GetApiKey(string providerId, CancellationToken cancellation = default)
        => (await store.Load(cancellation)).ApiKeys.GetValueOrDefault(providerId);

    /// <inheritdoc />
    public async Task<bool> IsSignedIn(IAgentProvider provider, CancellationToken cancellation = default)
        => !provider.RequiresSignIn || !string.IsNullOrEmpty(await GetApiKey(provider.Id, cancellation)) || (await provider.GetAuthStatus(cancellation)).LoggedIn;

    /// <inheritdoc />
    public async Task<string?> SaveApiKey(IAgentProvider provider, string apiKey, CancellationToken cancellation = default)
    {
        PromptTestResult test = await provider.CreateProvider().Test(apiKey, cancellation);
        if (!test.IsAvailable)
        {
            return test.Error ?? "The key did not work.";
        }

        AgentSettings settings = await store.Load(cancellation);
        settings.ApiKeys[provider.Id] = apiKey;
        await store.Save(settings, cancellation);
        return null;
    }
}
