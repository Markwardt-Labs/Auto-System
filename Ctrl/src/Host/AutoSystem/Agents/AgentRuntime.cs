namespace Markwardt.ControlScript;

/// <summary>
/// The agent layer of a runtime on top of the lazily built core services: the open sessions, the open setup flows, the value conversions, and the helpers the agent namespaces share (the permission check, streams and error mapping).
/// </summary>
internal interface IAgentRuntime
{
    /// <summary>
    /// Gets the core services, built on first use.
    /// </summary>
    IAutoSystemServices Services { get; }

    /// <summary>
    /// Gets the open sessions.
    /// </summary>
    IAgentSessionHub Sessions { get; }

    /// <summary>
    /// Gets the open agent creation flows.
    /// </summary>
    ISetupFlows Flows { get; }

    /// <summary>
    /// Gets the conversions between core types and script values.
    /// </summary>
    IAgentValues Values { get; }

    /// <summary>
    /// Gets the record of whether the introduction was seen.
    /// </summary>
    AutoSystem.ITourState Tour { get; }

    /// <summary>
    /// Gets the markers the display start script leaves.
    /// </summary>
    AutoSystem.IBootState BootState { get; }

    /// <summary>
    /// Gets the reader of the system log.
    /// </summary>
    AutoSystem.IBootLog BootLog { get; }

    /// <summary>
    /// Requires the <c>Agents</c> permission of the calling instance.
    /// </summary>
    /// <param name="operation">What the call does, for the message.</param>
    /// <returns>The calling instance.</returns>
    IInstanceContext Require(string operation);

    /// <summary>
    /// Runs a call of the core library and turns the exceptions it uses for refusals into a <c>ProcessError</c>.
    /// </summary>
    /// <param name="body">The call.</param>
    /// <returns>Its result.</returns>
    ValueTask<ScriptValue> Guard(Func<Task<ScriptValue>> body);

    /// <summary>
    /// Wraps a feed in a script <c>Stream</c> that the instance releases when it stops.
    /// </summary>
    /// <typeparam name="TItem">The feed's item type.</typeparam>
    /// <param name="context">The calling instance.</param>
    /// <param name="feed">The feed.</param>
    /// <param name="project">Turns an item into the value the stream yields.</param>
    /// <returns>The stream.</returns>
    ScriptValue Follow<TItem>(IInstanceContext context, IEventFeed<TItem> feed, Func<TItem, ValueTask<ScriptValue>> project)
        where TItem : class;

    /// <summary>
    /// Creates a feed that gets one item whenever an event of the core library fires, with at most one item waiting, for a consumer that answers by reading the current state.
    /// </summary>
    /// <param name="attach">Subscribes the handler it is given.</param>
    /// <param name="detach">Unsubscribes what <paramref name="attach" /> subscribed.</param>
    /// <param name="initial">Whether the first item is there at once.</param>
    /// <returns>The feed.</returns>
    IEventFeed<string> Signal(Action<Action> attach, Action<Action> detach, bool initial = true);
}

/// <inheritdoc />
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="services">The core services, built on first use.</param>
/// <param name="json">Converts between Json and script values.</param>
internal sealed class AgentRuntime(IInstanceContextAccessor accessor, Lazy<IAutoSystemServices> services, IJsonFormat json) : IAgentRuntime
{
    private readonly Lazy<IAgentSessionHub> sessions = new(() => new AgentSessionHub(services.Value.Sessions, services.Value.SessionNames, services.Value.SessionStates));
    private readonly Lazy<ISetupFlows> flows = new(() => new SetupFlows(services.Value));
    private readonly Lazy<AutoSystem.ITourState> tour = new(() => new AutoSystem.TourState(services.Value.Paths));
    private readonly Lazy<AutoSystem.IBootState> bootState = new(() => new AutoSystem.BootState(services.Value.Paths));
    private readonly Lazy<AutoSystem.IBootLog> bootLog = new(() => new AutoSystem.BootLog(services.Value.Runner));

    /// <inheritdoc />
    public IAutoSystemServices Services => services.Value;

    /// <inheritdoc />
    public IAgentSessionHub Sessions => sessions.Value;

    /// <inheritdoc />
    public ISetupFlows Flows => flows.Value;

    /// <inheritdoc />
    public IAgentValues Values { get; } = new AgentValues(json);

    /// <inheritdoc />
    public AutoSystem.ITourState Tour => tour.Value;

    /// <inheritdoc />
    public AutoSystem.IBootState BootState => bootState.Value;

    /// <inheritdoc />
    public AutoSystem.IBootLog BootLog => bootLog.Value;

    /// <inheritdoc />
    public IInstanceContext Require(string operation)
    {
        IInstanceContext context = accessor.Current;
        context.Permissions.Require("Agents", operation);
        return context;
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Guard(Func<Task<ScriptValue>> body)
    {
        try
        {
            return await body();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or LiveAi.PromptSessionException)
        {
            throw ScriptException.ProcessError(exception.Message);
        }
    }

    /// <inheritdoc />
    public ScriptValue Follow<TItem>(IInstanceContext context, IEventFeed<TItem> feed, Func<TItem, ValueTask<ScriptValue>> project)
        where TItem : class
    {
        context.Resources.Track(feed);
        return new StreamHandle(async next =>
        {
            TItem? item = await feed.Next(next);
            return item is null ? null : await project(item);
        }, async () =>
        {
            context.Resources.Release(feed);
            await feed.DisposeAsync();
        });
    }

    /// <inheritdoc />
    public IEventFeed<string> Signal(Action<Action> attach, Action<Action> detach, bool initial = true)
    {
        EventFeed<string>? feed = null;
        Action handler = () => feed?.Push("changed");
        feed = new EventFeed<string>(() => detach(handler), true);
        attach(handler);
        if (initial)
        {
            feed.Push("changed");
        }

        return feed;
    }
}
