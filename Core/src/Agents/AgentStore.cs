namespace Markwardt.AutoSystem;

/// <summary>Keeps the agents of this machine and which one is the default.</summary>
public interface IAgentStore
{
    /// <summary>Raised after the agents or the default changed.</summary>
    event Action? Changed;

    /// <summary>Lists the agents in the order they were added.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<AgentEntry>> List(CancellationToken cancellation = default);

    /// <summary>Finds an agent by identifier.</summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<AgentEntry?> Get(string? id, CancellationToken cancellation = default);

    /// <summary>Gets the default agent, which is the one a new session uses, or null when there are no agents.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<AgentEntry?> GetDefault(CancellationToken cancellation = default);

    /// <summary>Adds an agent, or replaces the one with the same identifier. The first agent becomes the default.</summary>
    /// <param name="agent">The agent.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Save(AgentEntry agent, CancellationToken cancellation = default);

    /// <summary>Deletes an agent. The last agent cannot be deleted, and when the default is deleted the first remaining agent becomes the default.</summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>Whether the agent was deleted.</returns>
    Task<bool> Delete(string id, CancellationToken cancellation = default);

    /// <summary>Makes an agent the default.</summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <exception cref="ArgumentException">There is no such agent.</exception>
    Task SetDefault(string id, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class AgentStore(AutoSystemPaths paths) : IAgentStore
{
    private readonly JsonFileStore<AgentRoster> store = new(paths.Agents);
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentEntry>> List(CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Agents;

    /// <inheritdoc />
    public async Task<AgentEntry?> Get(string? id, CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Agents.FirstOrDefault(agent => agent.Id == id);

    /// <inheritdoc />
    public async Task<AgentEntry?> GetDefault(CancellationToken cancellation = default)
    {
        AgentRoster roster = await store.Load(cancellation);
        return roster.Agents.FirstOrDefault(agent => agent.Id == roster.DefaultId) ?? roster.Agents.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task Save(AgentEntry agent, CancellationToken cancellation = default)
    {
        await Change(
            roster =>
            {
                int index = roster.Agents.FindIndex(existing => existing.Id == agent.Id);
                if (index >= 0)
                {
                    roster.Agents[index] = agent;
                }
                else
                {
                    roster.Agents.Add(agent);
                }

                if (roster.Agents.All(existing => existing.Id != roster.DefaultId))
                {
                    roster.DefaultId = agent.Id;
                }

                return true;
            },
            cancellation);
    }

    /// <inheritdoc />
    public Task<bool> Delete(string id, CancellationToken cancellation = default)
        => Change(
            roster =>
            {
                if (roster.Agents.Count <= 1 || roster.Agents.RemoveAll(agent => agent.Id == id) == 0)
                {
                    return false;
                }

                if (roster.DefaultId == id)
                {
                    roster.DefaultId = roster.Agents[0].Id;
                }

                return true;
            },
            cancellation);

    /// <inheritdoc />
    public async Task SetDefault(string id, CancellationToken cancellation = default)
    {
        bool found = await Change(
            roster =>
            {
                if (roster.Agents.All(agent => agent.Id != id))
                {
                    return false;
                }

                roster.DefaultId = id;
                return true;
            },
            cancellation);
        if (!found)
        {
            throw new ArgumentException($"There is no agent {id}.", nameof(id));
        }
    }

    private async Task<bool> Change(Func<AgentRoster, bool> change, CancellationToken cancellation)
    {
        bool changed;
        await gate.WaitAsync(cancellation);
        try
        {
            AgentRoster roster = await store.Load(cancellation);
            changed = change(roster);
            if (changed)
            {
                await store.Save(roster, cancellation);
            }
        }
        finally
        {
            gate.Release();
        }

        if (changed)
        {
            Changed?.Invoke();
        }

        return changed;
    }
}
