namespace Markwardt.ControlScript;

/// <summary>
/// One sandbox that holds a fresh instance of the file under test: a private instance manager with its own folders, data store, clock and trust records.
/// </summary>
internal interface ITestEnvironment : IAsyncDisposable
{
    /// <summary>
    /// Gets the session shared with the instance.
    /// </summary>
    ITestSession Session { get; }

    /// <summary>
    /// Gets the instance, which keeps its identity across restarts.
    /// </summary>
    IInstance Instance { get; }

    /// <summary>
    /// Stops the instance and starts the file again, optionally with the saved states replaced by the given values.
    /// </summary>
    /// <param name="replaceStored">Whether <paramref name="stored"/> replaces the saved states.</param>
    /// <param name="stored">The saved values by persisted state name, in the form they have in the storage file.</param>
    /// <param name="cancellation">Cancels the restart.</param>
    /// <returns>A task completing when the new run is up.</returns>
    /// <exception cref="InstanceStartException">The new run failed to start.</exception>
    ValueTask Restart(bool replaceStored, IReadOnlyDictionary<string, ScriptValue> stored, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="session">The session.</param>
/// <param name="instance">The instance.</param>
/// <param name="manager">The private instance manager.</param>
/// <param name="host">The host services of the sandbox, whose data store holds the saved states.</param>
/// <param name="root">The throwaway folder to delete when the environment is disposed.</param>
internal sealed class TestEnvironment(ITestSession session, IInstance instance, IInstanceManager manager, IHostServices host, string root) : ITestEnvironment
{
    private int disposed;

    /// <inheritdoc />
    public ITestSession Session { get; } = session;

    /// <inheritdoc />
    public IInstance Instance { get; } = instance;

    /// <inheritdoc />
    public async ValueTask Restart(bool replaceStored, IReadOnlyDictionary<string, ScriptValue> stored, CancellationToken cancellation = default)
    {
        IInstanceRun? previous = Session.Run;
        string application = previous?.StorageName ?? string.Empty;
        HashSet<string> secrets = [.. (previous?.Program?.Definitions ?? []).OfType<StateDefinition>().Where(state => state.Variable.IsSecret).Select(state => state.Name)];
        await Instance.Stop(cancellation);
        if (replaceStored && application.Length > 0)
        {
            string prefix = $"app/{application}/";
            foreach (string key in await host.StoreAccess.Keys(prefix, cancellation))
            {
                await host.StoreAccess.Remove(key, "test", cancellation);
            }

            foreach (KeyValuePair<string, ScriptValue> entry in stored.Where(entry => !secrets.Contains(entry.Key)))
            {
                await host.StoreAccess.Set($"{prefix}state/{entry.Key}", entry.Value, "test", cancellation);
            }
        }

        await Instance.Restart(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
        {
            return;
        }

        try
        {
            await manager.DisposeAsync();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(root, true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
