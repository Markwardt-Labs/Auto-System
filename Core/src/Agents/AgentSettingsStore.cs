namespace Markwardt.AutoSystem;

/// <summary>Persists the credentials of the providers.</summary>
public interface IAgentSettingsStore
{
    /// <summary>Loads the settings.</summary>
    /// <param name="cancellation">Cancels the load.</param>
    Task<AgentSettings> Load(CancellationToken cancellation = default);

    /// <summary>Saves the settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="cancellation">Cancels the save.</param>
    Task Save(AgentSettings settings, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class AgentSettingsStore(AutoSystemPaths paths) : IAgentSettingsStore
{
    private readonly JsonFileStore<AgentSettings> store = new(paths.AgentSettings);

    /// <inheritdoc />
    public Task<AgentSettings> Load(CancellationToken cancellation = default)
        => store.Load(cancellation);

    /// <inheritdoc />
    public Task Save(AgentSettings settings, CancellationToken cancellation = default)
        => store.Save(settings, cancellation);
}
