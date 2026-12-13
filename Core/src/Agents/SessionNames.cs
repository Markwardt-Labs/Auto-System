namespace Markwardt.AutoSystem;

/// <summary>Remembers the user's names for agent sessions.</summary>
public interface ISessionNames
{
    /// <summary>Gets the name of a session, or null when it has none.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string?> Get(string id, CancellationToken cancellation = default);

    /// <summary>Names a session; a blank name removes the name.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="name">The name.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Set(string id, string? name, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class SessionNames(AutoSystemPaths paths) : ISessionNames
{
    private readonly JsonFileStore<SessionNameData> store = new(paths.SessionNames);

    /// <inheritdoc />
    public async Task<string?> Get(string id, CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Names.GetValueOrDefault(id);

    /// <inheritdoc />
    public Task Set(string id, string? name, CancellationToken cancellation = default)
        => store.Update(
            data =>
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    data.Names.Remove(id);
                }
                else
                {
                    data.Names[id] = name.Trim();
                }

                return true;
            },
            cancellation);
}
