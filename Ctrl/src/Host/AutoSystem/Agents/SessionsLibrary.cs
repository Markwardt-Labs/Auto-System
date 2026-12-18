namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Sessions</c> namespace: the conversations with agents. Sessions are addressed by their identifier, stay open in the runtime while a script looks at another, and report what happens in them as a stream of event maps.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class SessionsLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    private AutoSystem.IAgentService Service => runtime.Services.AgentService;

    private async Task<ScriptValue> ListSessions(CancellationToken cancellation)
    {
        JsonArray items = [];
        foreach (AutoSystem.SessionSummary session in await Service.List(cancellation))
        {
            items.Add(new JsonObject
            {
                ["id"] = session.Id,
                ["name"] = session.Name,
                ["created"] = session.Created?.ToString("O", CultureInfo.InvariantCulture),
                ["isStarted"] = session.IsStarted,
                ["completed"] = session.CompletedAt is not null,
                ["completedAt"] = session.CompletedAt?.ToString("O", CultureInfo.InvariantCulture),
                ["working"] = session.Working,
                ["step"] = session.Step,
            });
        }

        return runtime.Values.Script(items);
    }

    private async Task<ScriptValue> Agent(AutoSystem.AgentEntry? agent, CancellationToken cancellation)
        => agent is null ? NullValue.Instance : runtime.Values.Script(runtime.Values.Agent(agent, (await runtime.Services.Agents.GetDefault(cancellation))?.Id));

    // A call that answers nothing, on behalf of a function of the namespace.
    private async ValueTask<ScriptValue> Act(string operation, Func<Task> call)
    {
        runtime.Require(operation);
        return await runtime.Guard(async () =>
        {
            await call();
            return NullValue.Instance;
        });
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Sessions";
        registry.FunctionTaskSlot(owner, "List()", "The stored sessions, newest first, as Maps with id, name (null when the user gave none), created (an Iso8601 text or null), isStarted, completed, completedAt, working and step (what a working agent is doing right now, or null).", async (_, cancellation) =>
        {
            runtime.Require("Listing agent sessions");
            return await runtime.Guard(() => ListSessions(cancellation));
        }, true);
        registry.FunctionTaskSlot(owner, "Create(agent = null)", "Creates a session that runs with the agent of that identifier, or the default agent, keeps it open and returns its identifier.", async (arguments, cancellation) =>
        {
            runtime.Require("Starting an agent session");
            return await runtime.Guard(async () => new TextValue(await Service.Create(arguments.IsNull(0) ? null : arguments.Text(0), cancellation)));
        }, true);
        registry.FunctionTaskSlot(owner, "Open(session)", "Opens a stored session unless it is open and returns the Map of the agent it runs with, or null.", async (arguments, cancellation) =>
        {
            runtime.Require("Opening an agent session");
            return await runtime.Guard(async () => await Agent(await Service.Open(arguments.Text(0), cancellation), cancellation));
        }, true);
        registry.FunctionTaskSlot(owner, "History(session, limit = 80)", "The newest events of a session, oldest first, as event Maps of the kinds input, message, toolCall, toolResult and failure.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading an agent session");
            return await runtime.Guard(async () => runtime.Values.Script(new JsonArray([.. (await Service.History(arguments.Text(0), (int)arguments.Integer(1), cancellation)).Select(item => (JsonNode?)runtime.Values.Event(item))])));
        }, true);
        registry.FunctionTaskSlot(owner, "Prepare()", "Starts a session for the default agent ahead of the next request and again whenever an agent finishes, so that a request does not wait for the agent's process to start. Create hands it out; it is not listed until then.", (_, cancellation)
            => Prepare(cancellation), true);
        registry.FunctionTaskSlot(owner, "Send(session, text, note = null, attachments = null)", "Sends a message to the agent, opening the session first and moving it out of the completed ones. The note is told to the agent with the message without being part of the conversation shown. The attachments are a List of file paths that go with the message, such as a screenshot.", async (arguments, cancellation) =>
        {
            IReadOnlyList<string>? attachments = arguments.IsNull(3) ? null : [.. arguments.As<ListValue>(3).Items.Select(item => item.ToText())];
            return await Act("Sending a message to the agent", () => Service.Send(arguments.Text(0), arguments.Text(1), arguments.OptionalText(2), attachments, cancellation));
        }, true);
        registry.FunctionTaskSlot(owner, "Retry(session, agent)", "Gives the last message of a session to another agent and returns the identifier of the session that has it: the same one when the agent runs on the same provider, else a new one, and the old one is completed.", async (arguments, cancellation) =>
        {
            runtime.Require("Retrying with another agent");
            return await runtime.Guard(async () => new TextValue(await Service.Retry(arguments.Text(0), arguments.Text(1), cancellation)));
        }, true);
        registry.FunctionTaskSlot(owner, "Interrupt(session)", "Interrupts the agent of an open session.", async (arguments, cancellation)
            => await Act("Interrupting the agent", () => Service.Interrupt(arguments.Text(0), cancellation)), true);
        registry.FunctionTaskSlot(owner, "Close(session)", "Stops keeping a session open; it stays stored.", async (arguments, cancellation)
            => await Act("Closing an agent session", () => Service.Close(arguments.Text(0), cancellation)), true);
        registry.FunctionTaskSlot(owner, "Delete(session)", "Deletes a session with its name and completion mark.", async (arguments, cancellation)
            => await Act("Deleting an agent session", () => Service.Delete(arguments.Text(0), cancellation)), true);
        registry.FunctionTaskSlot(owner, "Rename(session, name)", "Names a session; a blank name removes the name.", async (arguments, cancellation)
            => await Act("Renaming an agent session", () => Service.Rename(arguments.Text(0), arguments.OptionalText(1), cancellation)), true);
        registry.FunctionTaskSlot(owner, "Complete(session)", "Marks a session completed.", async (arguments, cancellation)
            => await Act("Completing an agent session", () => Service.Complete(arguments.Text(0), cancellation)), true);
        registry.FunctionTaskSlot(owner, "Reopen(session)", "Marks a completed session as not completed.", async (arguments, cancellation)
            => await Act("Reopening an agent session", () => Service.Reopen(arguments.Text(0), cancellation)), true);
        registry.FunctionTaskSlot(owner, "Expired(age)", "The identifiers of the sessions that were completed longer ago than the Duration.", async (arguments, cancellation) =>
        {
            runtime.Require("Listing expired agent sessions");
            long nanoseconds = arguments.As<DurationValue>(0).Nanoseconds;
            return await runtime.Guard(async () => ListValue.Of((await Service.Expired(TimeSpan.FromTicks(nanoseconds / 100), cancellation)).Select(id => (ScriptValue)new TextValue(id))));
        }, true);
        registry.FunctionTaskSlot(owner, "Agent(session)", "The Map of the agent a session runs with (the default agent when that is not known), or null when there are no agents.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading the agent of a session");
            return await runtime.Guard(async () => await Agent(await Service.GetAgent(arguments.Text(0), cancellation), cancellation));
        }, true);
        registry.FunctionTaskSlot(owner, "SwitchAgent(session, agent)", "Makes an open session run with another agent of the same provider. An agent of another provider throws ProcessError, because a conversation cannot move between tools.", async (arguments, cancellation)
            => await Act("Switching the agent of a session", () => Service.SwitchAgent(arguments.Text(0), arguments.Text(1), cancellation)), true);
        registry.FunctionSlot(owner, "IsWorking(session)", "Whether the agent of an open session is working.", arguments =>
        {
            runtime.Require("Reading an agent session");
            return Service.IsWorking(arguments.Text(0));
        });
        registry.FunctionSlot(owner, "Events(session = null)", "A Stream of the live events of one open session, or of every open session, as Maps with session and kind (delta, message, input, toolCall, toolResult, failure, state, interrupted, escalated, which says that a large request goes on at high effort, resumed, which says that work a restart cut off was taken up again, or reconnected, with an empty session, which says that the agent service was restarted and what was shown has to be read again) and the fields text, id, name, input, output, isError and working that the kind uses.", arguments =>
        {
            IInstanceContext context = runtime.Require("Following agent sessions");
            AutoSystem.IAgentService service = Service;
            string? session = arguments.OptionalText(0);
            Action<AutoSystem.AgentEvent>? handler = null;
            EventFeed<AutoSystem.AgentEvent> feed = new(() => service.Activity -= handler);
            handler = entry =>
            {
                if (session is null || entry.Session == session || entry.Kind == "reconnected")
                {
                    feed.Push(entry);
                }
            };
            service.Activity += handler;
            return runtime.Follow(context, feed, item => ValueTask.FromResult(runtime.Values.Script(runtime.Values.Event(item))));
        });
        registry.FunctionSlot(owner, "Changes()", "A Stream of Maps with a session identifier, one whenever a session is created, renamed, completed, reopened or deleted by anyone; the identifier is empty when the agent service was restarted.", _ =>
        {
            IInstanceContext context = runtime.Require("Following agent sessions");
            AutoSystem.IAgentService service = Service;
            EventFeed<string>? feed = null;
            Action<string> handler = id => feed?.Push(id);
            feed = new EventFeed<string>(() => service.SessionChanged -= handler);
            service.SessionChanged += handler;
            return runtime.Follow(context, feed, id => ValueTask.FromResult<ScriptValue>(MapValue.Of([new("session", id)])));
        });
        RegisterStanding(registry, owner);
        RegisterSnapshots(registry, owner);
    }

    private void RegisterStanding(IBuiltinRegistry registry, string owner)
    {
        registry.FunctionTaskSlot(owner, "Standing()", "The requests the agent is asked again by itself, as Maps with id, request, trigger, enabled, lastRun (an Iso8601 text or null) and lastSession.", async (_, cancellation) =>
        {
            runtime.Require("Listing standing requests");
            return await runtime.Guard(async () => runtime.Values.Script(new JsonArray([.. (await runtime.Services.Standing.List(cancellation)).Select(item => (JsonNode?)new JsonObject
            {
                ["id"] = item.Id,
                ["request"] = item.Request,
                ["trigger"] = item.Trigger,
                ["enabled"] = item.Enabled,
                ["lastRun"] = item.LastRun?.ToString("O", CultureInfo.InvariantCulture),
                ["lastSession"] = item.LastSession,
            })])));
        }, true);
        registry.FunctionTaskSlot(owner, "AddStanding(request, trigger)", "Arranges a standing request and returns its number. The trigger is one of: every 30m (or 2h, 1d), in 20m (once, after that long), at 2026-12-31 15:30 (once, local time), daily 03:00, weekly sun 03:00, boot, service-failed, disk-low 10, drive-added [LABEL], file-changes /path.", async (arguments, cancellation) =>
        {
            runtime.Require("Adding a standing request");
            return await runtime.Guard(async () => runtime.Values.Script(JsonValue.Create((await runtime.Services.Standing.Add(arguments.Text(0), arguments.Text(1), cancellation)).Id)));
        }, true);
        registry.FunctionTaskSlot(owner, "RemoveStanding(id)", "Removes a standing request.", async (arguments, cancellation)
            => await Act("Removing a standing request", () => runtime.Services.Standing.Remove((int)arguments.Integer(0), cancellation)), true);
        registry.FunctionTaskSlot(owner, "EnableStanding(id, enabled)", "Turns a standing request on or off.", async (arguments, cancellation) =>
        {
            bool enabled = arguments.Condition(1);
            return await Act("Changing a standing request", () => runtime.Services.Standing.Change((int)arguments.Integer(0), request => request with { Enabled = enabled }, cancellation));
        }, true);
    }

    private void RegisterSnapshots(IBuiltinRegistry registry, string owner)
    {
        registry.FunctionTaskSlot(owner, "Snapshots()", "The saved states of the system, newest first, as Maps with id, taken (an Iso8601 text), label and session (the session that was about to work, or null). Empty on a system that cannot take snapshots.", async (_, cancellation) =>
        {
            runtime.Require("Listing snapshots");
            return await runtime.Guard(async () => runtime.Values.Script(new JsonArray([.. (await runtime.Services.Snapshots.List(cancellation)).Select(item => (JsonNode?)new JsonObject
            {
                ["id"] = item.Id,
                ["taken"] = item.Taken.ToString("O", CultureInfo.InvariantCulture),
                ["label"] = item.Label,
                ["session"] = item.Session,
            })])));
        }, true);
        registry.FunctionTaskSlot(owner, "Altered(snapshot)", "What changed since a snapshot: packages, system settings and shell scripts, as text.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading a snapshot");
            return await runtime.Guard(async () => new TextValue(await runtime.Services.Snapshots.Changes(arguments.Text(0), cancellation)));
        }, true);
        registry.FunctionTaskSlot(owner, "Undo(snapshot)", "Puts the system back to a snapshot at the next start of the computer. The user's files stay as they are. Restart afterwards with System.Reboot().", async (arguments, cancellation)
            => await Act("Undoing changes to the system", () => runtime.Services.Snapshots.Restore(arguments.Text(0), cancellation)), true);
    }

    private async ValueTask<Slot> Prepare(CancellationToken cancellation)
    {
        runtime.Require("Preparing an agent session");
        return await runtime.Guard(async () =>
        {
            await Service.Prepare(cancellation);
            return NullValue.Instance;
        });
    }
}
