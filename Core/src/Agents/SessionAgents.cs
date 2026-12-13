namespace Markwardt.AutoSystem;

/// <summary>Remembers which agent each session runs with.</summary>
public interface ISessionAgents
{
    /// <summary>Gets the identifier of the agent of a session, or null when it is not known.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string?> Get(string id, CancellationToken cancellation = default);

    /// <summary>Remembers the agent of a session; a null agent forgets it.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="agentId">The agent identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Set(string id, string? agentId, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class SessionAgents(AutoSystemPaths paths) : ISessionAgents
{
    private readonly JsonFileStore<SessionAgentData> store = new(paths.SessionAgents);

    /// <inheritdoc />
    public async Task<string?> Get(string id, CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Agents.GetValueOrDefault(id);

    /// <inheritdoc />
    public Task Set(string id, string? agentId, CancellationToken cancellation = default)
        => store.Update(
            data =>
            {
                if (agentId is null)
                {
                    data.Agents.Remove(id);
                }
                else
                {
                    data.Agents[id] = agentId;
                }

                return true;
            },
            cancellation);
}
