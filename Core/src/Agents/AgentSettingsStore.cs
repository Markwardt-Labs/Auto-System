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

    /// <summary>Changes the settings while no other program changes them.</summary>
    /// <param name="change">Changes the loaded settings and tells whether they have to be written.</param>
    /// <param name="cancellation">Cancels the change.</param>
    /// <returns>Whether the settings were written.</returns>
    Task<bool> Update(Func<AgentSettings, bool> change, CancellationToken cancellation = default);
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

    /// <inheritdoc />
    public Task<bool> Update(Func<AgentSettings, bool> change, CancellationToken cancellation = default)
        => store.Update(change, cancellation);
}
