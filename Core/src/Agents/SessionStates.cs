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

    /// <summary>Tells whether a session runs at high effort.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> IsEscalated(string id, CancellationToken cancellation = default);

    /// <summary>Marks a session as one that runs at high effort from now on.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Escalate(string id, CancellationToken cancellation = default);

    /// <summary>Gets the session that was started ahead of the next request, or null.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string?> Spare(CancellationToken cancellation = default);

    /// <summary>Remembers the session that was started ahead of the next request.</summary>
    /// <param name="id">The session identifier, or null when there is none.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task SetSpare(string? id, CancellationToken cancellation = default);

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
    private readonly SemaphoreSlim changing = new(1, 1);

    /// <inheritdoc />
    public event Action<string>? Changed;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, DateTimeOffset>> Completed(CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Completed;

    /// <inheritdoc />
    public async Task Complete(string id, CancellationToken cancellation = default)
    {
        await Change(data =>
        {
            data.Completed[id] = clock.GetUtcNow();
            return true;
        }, cancellation);
        Changed?.Invoke(id);
    }

    /// <inheritdoc />
    public async Task Reopen(string id, CancellationToken cancellation = default)
    {
        if (await Change(data => data.Completed.Remove(id), cancellation))
        {
            Changed?.Invoke(id);
        }
    }

    /// <inheritdoc />
    public async Task<bool> IsEscalated(string id, CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Escalated.Contains(id);

    /// <inheritdoc />
    public async Task Escalate(string id, CancellationToken cancellation = default)
        => await Change(data => data.Escalated.Add(id), cancellation);

    /// <inheritdoc />
    public async Task<string?> Spare(CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Spare;

    /// <inheritdoc />
    public async Task SetSpare(string? id, CancellationToken cancellation = default)
        => await Change(data =>
        {
            bool changed = data.Spare != id;
            data.Spare = id;
            return changed;
        }, cancellation);

    /// <inheritdoc />
    public async Task Forget(string id, CancellationToken cancellation = default)
        => await Change(data => data.Completed.Remove(id) | data.Escalated.Remove(id), cancellation);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> Expired(TimeSpan age, CancellationToken cancellation = default)
    {
        DateTimeOffset limit = clock.GetUtcNow() - age;
        return [.. (await store.Load(cancellation)).Completed.Where(entry => entry.Value <= limit).Select(entry => entry.Key)];
    }

    private async Task<bool> Change(Func<SessionStateData, bool> change, CancellationToken cancellation = default)
    {
        await changing.WaitAsync(cancellation);
        try
        {
            SessionStateData data = await store.Load(cancellation);
            if (!change(data))
            {
                return false;
            }

            await store.Save(data, cancellation);
            return true;
        }
        finally
        {
            changing.Release();
        }
    }
}
