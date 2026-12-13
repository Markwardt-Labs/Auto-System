namespace Markwardt.AutoSystem;

/// <summary>Remembers which sessions have an agent at work, so that work that was cut off can be taken up again.</summary>
public interface ITurnStore
{
    /// <summary>Gets the sessions that are at work, each with how often it was already taken up again.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyDictionary<string, int>> All(CancellationToken cancellation = default);

    /// <summary>Records that a session is at work.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="resumes">How often the work was taken up again, or null to keep what is recorded, or zero for a new record.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Record(string id, int? resumes = null, CancellationToken cancellation = default);

    /// <summary>Records that a session is not at work.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Forget(string id, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class TurnStore(AutoSystemPaths paths) : ITurnStore
{
    private readonly JsonFileStore<TurnData> store = new(paths.Turns);

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, int>> All(CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Turns;

    /// <inheritdoc />
    public Task Record(string id, int? resumes = null, CancellationToken cancellation = default)
        => store.Update(
            data =>
            {
                bool known = data.Turns.TryGetValue(id, out int current);
                int wanted = resumes ?? current;
                data.Turns[id] = wanted;
                return !known || wanted != current;
            },
            cancellation);

    /// <inheritdoc />
    public Task Forget(string id, CancellationToken cancellation = default)
        => store.Update(data => data.Turns.Remove(id), cancellation);
}
