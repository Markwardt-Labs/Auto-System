namespace Markwardt.AutoSystem;

/// <summary>Persists the setup progress so it resumes after a restart.</summary>
public interface ISetupStateStore
{
    /// <summary>Loads the progress.</summary>
    /// <param name="cancellation">Cancels the load.</param>
    Task<SetupState> Load(CancellationToken cancellation = default);

    /// <summary>Saves the progress.</summary>
    /// <param name="state">The progress.</param>
    /// <param name="cancellation">Cancels the save.</param>
    Task Save(SetupState state, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class SetupStateStore(AutoSystemPaths paths) : ISetupStateStore
{
    private readonly JsonFileStore<SetupState> store = new(paths.SetupState);

    /// <inheritdoc />
    public Task<SetupState> Load(CancellationToken cancellation = default)
        => store.Load(cancellation);

    /// <inheritdoc />
    public Task Save(SetupState state, CancellationToken cancellation = default)
        => store.Save(state, cancellation);
}
