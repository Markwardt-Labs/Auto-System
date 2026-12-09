namespace Markwardt.ControlScript;

/// <summary>
/// The agent creation flows a runtime has open, which scripts address by identifier: flows they create themselves and the one the first run owns.
/// </summary>
internal interface ISetupFlows
{
    /// <summary>
    /// Gets the identifier under which the flow of the first run is found.
    /// </summary>
    string FirstRunId { get; }

    /// <summary>
    /// Starts a new flow at the choice of providers.
    /// </summary>
    /// <returns>The identifier of the flow.</returns>
    string Create();

    /// <summary>
    /// Finds a flow.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns>The flow.</returns>
    /// <exception cref="ScriptException">A <c>NotFoundError</c> when there is no such flow.</exception>
    AutoSystem.IAgentSetup Find(string id);

    /// <summary>
    /// Abandons a flow: it goes back to the start, which stops what it was running, and is forgotten. The flow of the first run is left alone.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Close(string id, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="services">The core services.</param>
internal sealed class SetupFlows(IAutoSystemServices services) : ISetupFlows
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, AutoSystem.IAgentSetup> flows = [];
    private int next;

    /// <inheritdoc />
    public string FirstRunId { get; } = "first-run";

    /// <inheritdoc />
    public string Create()
    {
        lock (gate)
        {
            string id = $"setup-{++next}";
            flows[id] = services.Setups.Create();
            return id;
        }
    }

    /// <inheritdoc />
    public AutoSystem.IAgentSetup Find(string id)
    {
        if (id == FirstRunId)
        {
            return services.FirstRun.Agent;
        }

        lock (gate)
        {
            return flows.TryGetValue(id, out AutoSystem.IAgentSetup? flow) ? flow : throw ScriptException.NotFoundError($"There is no agent setup '{id}'");
        }
    }

    /// <inheritdoc />
    public async Task Close(string id, CancellationToken cancellation = default)
    {
        AutoSystem.IAgentSetup? flow;
        lock (gate)
        {
            flows.Remove(id, out flow);
        }

        if (flow is not null)
        {
            await flow.Reset(cancellation);
        }
    }
}
