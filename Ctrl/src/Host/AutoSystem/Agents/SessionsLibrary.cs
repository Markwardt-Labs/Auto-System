namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Sessions</c> namespace: the conversations with agents. Sessions are addressed by their identifier, stay open in the runtime while a script looks at another, and report what happens in them as a stream of event maps.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class SessionsLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    private async Task<ScriptValue> ListSessions(CancellationToken cancellation)
    {
        IAutoSystemServices services = runtime.Services;
        IReadOnlyDictionary<string, DateTimeOffset> completed = await services.SessionStates.Completed(cancellation);
        JsonArray items = [];
        foreach (LiveAi.PromptSessionInfo info in await services.Sessions.List(cancellation))
        {
            items.Add(new JsonObject
            {
                ["id"] = info.Id,
                ["name"] = await services.SessionNames.Get(info.Id, cancellation),
                ["created"] = info.Created?.ToString("O", CultureInfo.InvariantCulture),
                ["isStarted"] = info.IsStarted,
                ["completed"] = completed.ContainsKey(info.Id),
                ["completedAt"] = completed.TryGetValue(info.Id, out DateTimeOffset when) ? when.ToString("O", CultureInfo.InvariantCulture) : null,
                ["working"] = runtime.Sessions.IsWorking(info.Id),
            });
        }

        return runtime.Values.Script(items);
    }

    private async Task<ScriptValue> AgentOf(string id, CancellationToken cancellation)
    {
        AutoSystem.AgentEntry? agent = await runtime.Services.Sessions.GetAgent(id, cancellation);
        return agent is null ? NullValue.Instance : runtime.Values.Script(runtime.Values.Agent(agent, (await runtime.Services.Agents.GetDefault(cancellation))?.Id));
    }

    private async Task<AutoSystem.AgentEntry> FindAgent(string id, CancellationToken cancellation)
        => await runtime.Services.Agents.Get(id, cancellation) ?? throw ScriptException.NotFoundError($"There is no agent '{id}'");

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Sessions";
        registry.FunctionTaskSlot(owner, "List()", "The stored sessions, newest first, as Maps with id, name (null when the user gave none), created (an Iso8601 text or null), isStarted, completed, completedAt and working.", async (_, cancellation) =>
        {
            runtime.Require("Listing agent sessions");
            return await runtime.Guard(() => ListSessions(cancellation));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Create(agent = null)", "Creates a session that runs with the agent of that identifier, or the default agent, keeps it open and returns its identifier.", async (arguments, cancellation) =>
        {
            runtime.Require("Starting an agent session");
            return await runtime.Guard(async () =>
            {
                AutoSystem.AgentEntry? agent = arguments.IsNull(0) ? null : await FindAgent(arguments.Text(0), cancellation);
                return new TextValue(await runtime.Sessions.Create(agent, cancellation));
            });
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Open(session)", "Opens a stored session unless it is open and returns the Map of the agent it runs with, or null.", async (arguments, cancellation) =>
        {
            runtime.Require("Opening an agent session");
            return await runtime.Guard(async () =>
            {
                await runtime.Sessions.Open(arguments.Text(0), cancellation);
                return await AgentOf(arguments.Text(0), cancellation);
            });
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "History(session, limit = 80)", "The newest events of a session, oldest first, as event Maps of the kinds input, message, toolCall, toolResult and failure.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading an agent session");
            return await runtime.Guard(async () => runtime.Values.Script(new JsonArray([.. (await runtime.Sessions.History(arguments.Text(0), (int)arguments.Integer(1), cancellation)).Select(item => (JsonNode?)runtime.Values.Event(item))])));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Prepare()", "Starts a session for the default agent ahead of the next request and again whenever an agent finishes, so that a request does not wait for the agent's process to start. Create hands it out; it is not listed until then.", async (_, cancellation) =>
        {
            runtime.Require("Preparing an agent session");
            await runtime.Sessions.Prepare(cancellation);
            return NullValue.Instance;
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Send(session, text, note = null)", "Sends a message to the agent, opening the session first and moving it out of the completed ones. The note is told to the agent with the message without being part of the conversation shown.", async (arguments, cancellation) =>
        {
            runtime.Require("Sending a message to the agent");
            return await runtime.Guard(async () =>
            {
                await runtime.Sessions.Send(arguments.Text(0), arguments.Text(1), arguments.OptionalText(2), cancellation);
                return NullValue.Instance;
            });
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Interrupt(session)", "Interrupts the agent of an open session.", async (arguments, cancellation) =>
        {
            runtime.Require("Interrupting the agent");
            return await runtime.Guard(async () =>
            {
                await runtime.Sessions.Interrupt(arguments.Text(0), cancellation);
                return NullValue.Instance;
            });
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Close(session)", "Stops keeping a session open in the runtime; it stays stored.", async (arguments, _) =>
        {
            runtime.Require("Closing an agent session");
            await runtime.Sessions.Close(arguments.Text(0));
            return NullValue.Instance;
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Delete(session)", "Deletes a session with its name and completion mark.", async (arguments, cancellation) =>
        {
            runtime.Require("Deleting an agent session");
            return await runtime.Guard(async () =>
            {
                await runtime.Sessions.Delete(arguments.Text(0), cancellation);
                return NullValue.Instance;
            });
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Rename(session, name)", "Names a session; a blank name removes the name.", async (arguments, cancellation) =>
        {
            runtime.Require("Renaming an agent session");
            await runtime.Services.SessionNames.Set(arguments.Text(0), arguments.OptionalText(1), cancellation);
            return NullValue.Instance;
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Complete(session)", "Marks a session completed.", async (arguments, cancellation) =>
        {
            runtime.Require("Completing an agent session");
            await runtime.Services.SessionStates.Complete(arguments.Text(0), cancellation);
            return NullValue.Instance;
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Reopen(session)", "Marks a completed session as not completed.", async (arguments, cancellation) =>
        {
            runtime.Require("Reopening an agent session");
            await runtime.Services.SessionStates.Reopen(arguments.Text(0), cancellation);
            return NullValue.Instance;
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Expired(age)", "The identifiers of the sessions that were completed longer ago than the Duration.", async (arguments, cancellation) =>
        {
            runtime.Require("Listing expired agent sessions");
            long nanoseconds = arguments.As<DurationValue>(0).Nanoseconds;
            IReadOnlyList<string> expired = await runtime.Services.SessionStates.Expired(TimeSpan.FromTicks(nanoseconds / 100), cancellation);
            return ListValue.Of(expired.Select(id => (ScriptValue)new TextValue(id)));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Agent(session)", "The Map of the agent a session runs with (the default agent when that is not known), or null when there are no agents.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading the agent of a session");
            return await runtime.Guard(() => AgentOf(arguments.Text(0), cancellation));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "SwitchAgent(session, agent)", "Makes an open session run with another agent of the same provider. An agent of another provider throws ProcessError, because a conversation cannot move between tools.", async (arguments, cancellation) =>
        {
            runtime.Require("Switching the agent of a session");
            return await runtime.Guard(async () =>
            {
                await runtime.Sessions.Switch(arguments.Text(0), await FindAgent(arguments.Text(1), cancellation), cancellation);
                return NullValue.Instance;
            });
        }, true, "Agents");
        registry.FunctionSlot(owner, "IsWorking(session)", "Whether the agent of an open session is working.", arguments =>
        {
            runtime.Require("Reading an agent session");
            return runtime.Sessions.IsWorking(arguments.Text(0));
        }, "Agents");
        registry.FunctionSlot(owner, "Events(session = null)", "A Stream of the live events of one open session, or of every open session, as Maps with session and kind (delta, message, input, toolCall, toolResult, failure, state, interrupted or escalated, which says that a large request goes on at high effort) and the fields text, id, name, input, output, isError and working that the kind uses.", arguments =>
        {
            IInstanceContext context = runtime.Require("Following agent sessions");
            return runtime.Follow(context, runtime.Sessions.Subscribe(arguments.OptionalText(0)), item => ValueTask.FromResult(runtime.Values.Script(runtime.Values.Event(item))));
        }, "Agents");
        registry.FunctionSlot(owner, "Changes()", "A Stream of Maps with a session identifier, one whenever a session is completed or reopened by anyone.", _ =>
        {
            IInstanceContext context = runtime.Require("Following agent sessions");
            AutoSystem.ISessionStates states = runtime.Services.SessionStates;
            EventFeed<string>? feed = null;
            Action<string> handler = id => feed?.Push(id);
            feed = new EventFeed<string>(() => states.Changed -= handler);
            states.Changed += handler;
            return runtime.Follow(context, feed, id => ValueTask.FromResult<ScriptValue>(MapValue.Of([new("session", id)])));
        }, "Agents");
    }
}
