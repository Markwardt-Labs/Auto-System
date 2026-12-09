namespace Markwardt.AutoSystem;

/// <summary>Remembers which agent sessions are completed.</summary>
public interface ISessionStates
{
    /// <summary>Raised with the session identifier when a session was completed or reopened.</summary>
    event Action<string>? Changed;

    /// <summary>Gets when each completed session was completed, by session identifier.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyDictionary<string, DateTimeOffset>> Completed(CancellationToken cancellation = default);

    /// <summary>Marks a session completed.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Complete(string id, CancellationToken cancellation = default);

    /// <summary>Marks a session as not completed.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Reopen(string id, CancellationToken cancellation = default);

    /// <summary>Forgets a session that is deleted.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Forget(string id, CancellationToken cancellation = default);

    /// <summary>Lists the sessions that were completed longer ago than the given age.</summary>
    /// <param name="age">The age.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<string>> Expired(TimeSpan age, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class SessionStates(AutoSystemPaths paths, TimeProvider clock) : ISessionStates
{
    private readonly JsonFileStore<SessionStateData> store = new(paths.SessionStates);

    /// <inheritdoc />
    public event Action<string>? Changed;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, DateTimeOffset>> Completed(CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Completed;

    /// <inheritdoc />
    public async Task Complete(string id, CancellationToken cancellation = default)
    {
        SessionStateData data = await store.Load(cancellation);
        data.Completed[id] = clock.GetUtcNow();
        await store.Save(data, cancellation);
        Changed?.Invoke(id);
    }

    /// <inheritdoc />
    public async Task Reopen(string id, CancellationToken cancellation = default)
    {
        SessionStateData data = await store.Load(cancellation);
        if (data.Completed.Remove(id))
        {
            await store.Save(data, cancellation);
            Changed?.Invoke(id);
        }
    }

    /// <inheritdoc />
    public async Task Forget(string id, CancellationToken cancellation = default)
    {
        SessionStateData data = await store.Load(cancellation);
        if (data.Completed.Remove(id))
        {
            await store.Save(data, cancellation);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> Expired(TimeSpan age, CancellationToken cancellation = default)
    {
        DateTimeOffset limit = clock.GetUtcNow() - age;
        return [.. (await store.Load(cancellation)).Completed.Where(entry => entry.Value <= limit).Select(entry => entry.Key)];
    }
}
