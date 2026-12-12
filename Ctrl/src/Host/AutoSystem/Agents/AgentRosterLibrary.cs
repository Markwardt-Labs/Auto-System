namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Agents</c> namespace: the agents of the machine, each a name that maps to a provider, a model and the values of the model's settings.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class AgentRosterLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Agents";
        registry.FunctionTaskSlot(owner, "List()", "The agents in the order they were added, as Maps with id, name, providerId, modelId (null for the provider's default model), settings (a Map of setting identifier to value) and isDefault.", async (_, cancellation) =>
        {
            runtime.Require("Listing agents");
            string? defaultId = (await runtime.Services.Agents.GetDefault(cancellation))?.Id;
            return runtime.Values.Script(new JsonArray([.. (await runtime.Services.Agents.List(cancellation)).Select(agent => (JsonNode?)runtime.Values.Agent(agent, defaultId))]));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Get(id)", "The agent with an identifier, or null.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading an agent");
            AutoSystem.AgentEntry? agent = await runtime.Services.Agents.Get(arguments.Text(0), cancellation);
            return agent is null ? NullValue.Instance : runtime.Values.Script(runtime.Values.Agent(agent, (await runtime.Services.Agents.GetDefault(cancellation))?.Id));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Default()", "The default agent, which new sessions use, or null when there are no agents.", async (_, cancellation) =>
        {
            runtime.Require("Reading the default agent");
            AutoSystem.AgentEntry? agent = await runtime.Services.Agents.GetDefault(cancellation);
            return agent is null ? NullValue.Instance : runtime.Values.Script(runtime.Values.Agent(agent, agent.Id));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Save(agent)", "Adds an agent or replaces the one with the same identifier. The Map needs name and providerId and may have id (a new one is made without it), modelId and settings. The first agent becomes the default. Returns the saved identifier.", async (arguments, cancellation) =>
        {
            runtime.Require("Saving an agent");
            AutoSystem.AgentEntry agent = runtime.Values.ParseAgent(arguments[0]);
            await runtime.Services.Agents.Save(agent, cancellation);
            return new TextValue(agent.Id);
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Delete(id)", "Deletes an agent and returns whether it did; the last agent cannot be deleted.", async (arguments, cancellation) =>
        {
            runtime.Require("Deleting an agent");
            return await runtime.Services.Agents.Delete(arguments.Text(0), cancellation);
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "SetDefault(id)", "Makes an agent the default. An unknown identifier throws ValueError.", async (arguments, cancellation) =>
        {
            runtime.Require("Choosing the default agent");
            return await runtime.Guard(async () =>
            {
                await runtime.Services.Agents.SetDefault(arguments.Text(0), cancellation);
                return NullValue.Instance;
            });
        }, true, "Agents");
        registry.FunctionSlot(owner, "Changes()", "A Stream of Maps, one whenever the agents or the default changed.", _ =>
        {
            IInstanceContext context = runtime.Require("Following the agents");
            AutoSystem.IAgentStore store = runtime.Services.Agents;
            return runtime.Follow(context, runtime.Signal(handler => store.Changed += handler, handler => store.Changed -= handler, false), _ => ValueTask.FromResult<ScriptValue>(MapValue.Of([new("changed", true)])));
        }, "Agents");
    }
}
