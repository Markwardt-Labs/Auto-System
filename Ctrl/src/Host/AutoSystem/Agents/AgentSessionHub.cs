namespace Markwardt.ControlScript;

/// <summary>
/// Keeps the agent sessions a runtime has open, so a conversation goes on while a script looks at another one, and fans their events out to the streams scripts hold.
/// </summary>
internal interface IAgentSessionHub
{
    /// <summary>
    /// Creates a session and keeps it open.
    /// </summary>
    /// <param name="agent">The agent that runs it, or <see langword="null" /> for the default agent.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The session identifier.</returns>
    Task<string> Create(AutoSystem.AgentEntry? agent, CancellationToken cancellation = default);

    /// <summary>
    /// Starts a session ahead of the next request, so that the request does not wait for the agent's process to start. From then on a new one is started whenever an agent finishes. A failure is ignored, since the request then starts its own session.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Prepare(CancellationToken cancellation = default);

    /// <summary>
    /// Opens a stored session unless it is open already.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Open(string id, CancellationToken cancellation = default);

    /// <summary>
    /// Sends a message, opening the session and reopening it when it was completed.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="text">The message.</param>
    /// <param name="note">What the agent is told with the message that is not part of it, or <see langword="null" />.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Send(string id, string text, string? note = null, CancellationToken cancellation = default);

    /// <summary>
    /// Interrupts the agent of an open session.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Interrupt(string id, CancellationToken cancellation = default);

    /// <summary>
    /// Stops keeping a session open; it stays stored.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    Task Close(string id);

    /// <summary>
    /// Deletes a session with its name and completion state.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Delete(string id, CancellationToken cancellation = default);

    /// <summary>
    /// Reads the newest events of a session.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="limit">The most events to read.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The events, oldest first.</returns>
    Task<IReadOnlyList<AgentEvent>> History(string id, int limit, CancellationToken cancellation = default);

    /// <summary>
    /// Makes an open session run with another agent of the same provider.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="agent">The agent.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Switch(string id, AutoSystem.AgentEntry agent, CancellationToken cancellation = default);

    /// <summary>
    /// Tells whether the agent of an open session is working.
    /// </summary>
    /// <param name="id">The session identifier.</param>
    /// <returns>False for a session that is not open.</returns>
    bool IsWorking(string id);

    /// <summary>
    /// Follows the live events of the open sessions.
    /// </summary>
    /// <param name="session">The session to follow, or <see langword="null" /> for every session.</param>
    /// <returns>The feed, which stops following when disposed.</returns>
    IEventFeed<AgentEvent> Subscribe(string? session);
}

/// <inheritdoc />
/// <param name="factory">Creates and loads sessions.</param>
/// <param name="names">Remembers the names of sessions.</param>
/// <param name="states">Remembers which sessions are completed.</param>
internal sealed class AgentSessionHub(AutoSystem.IAgentSessionFactory factory, AutoSystem.ISessionNames names, AutoSystem.ISessionStates states) : IAgentSessionHub
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, LiveAi.IPromptSession> open = [];
    private readonly Dictionary<string, IDisposable> relays = [];
    private readonly HashSet<string> working = [];
    private bool preparing;
    private readonly List<(string? Session, IEventFeed<AgentEvent> Feed)> subscribers = [];

    private LiveAi.IPromptSession Require(string id)
    {
        lock (gate)
        {
            return open.TryGetValue(id, out LiveAi.IPromptSession? session) ? session : throw ScriptException.NotFoundError($"The session '{id}' is not open");
        }
    }

    private void Attach(LiveAi.IPromptSession session)
    {
        lock (gate)
        {
            open[session.Id] = session;
            if (session.State != LiveAi.PromptSessionState.Waiting)
            {
                working.Add(session.Id);
            }

            relays[session.Id] = session.Output.Subscribe(new Relay(promptEvent => Publish(session, promptEvent)));
        }
    }

    private void Publish(LiveAi.IPromptSession session, LiveAi.PromptEvent promptEvent)
    {
        string id = session.Id;
        if (promptEvent is LiveAi.PromptInterruptedEvent or LiveAi.PromptFailureEvent)
        {
            // A request that was stopped or failed does not go on by itself.
            factory.TakeContinuation(session);
        }

        if (promptEvent is LiveAi.PromptStateEvent state)
        {
            if (state.State == LiveAi.PromptSessionState.Waiting && factory.TakeContinuation(session))
            {
                // The agent is not done: the session stays working while the rest of the request runs at high effort.
                Emit(new() { Session = id, Kind = "escalated" });
                _ = Task.Run(() => Continue(session));
                return;
            }

            bool prepare;
            lock (gate)
            {
                if (state.State == LiveAi.PromptSessionState.Waiting)
                {
                    working.Remove(id);
                }
                else
                {
                    working.Add(id);
                }

                prepare = preparing && state.State == LiveAi.PromptSessionState.Waiting;
            }

            if (prepare)
            {
                _ = Task.Run(() => PrepareQuietly());
            }
        }

        if (Map(id, promptEvent) is AgentEvent mapped)
        {
            Emit(mapped);
        }
    }

    private void Emit(AgentEvent mapped)
    {
        List<IEventFeed<AgentEvent>> targets;
        lock (gate)
        {
            targets = [.. subscribers.Where(subscriber => subscriber.Session is null || subscriber.Session == mapped.Session).Select(subscriber => subscriber.Feed)];
        }

        foreach (IEventFeed<AgentEvent> feed in targets)
        {
            feed.Push(mapped);
        }
    }

    private async Task Continue(LiveAi.IPromptSession session, CancellationToken cancellation = default)
    {
        try
        {
            await session.Send(AutoSystem.IAgentSessionFactory.ContinuationPrompt, cancellation: cancellation);
        }
        catch (Exception exception) when (exception is InvalidOperationException or LiveAi.PromptSessionException)
        {
            lock (gate)
            {
                working.Remove(session.Id);
            }

            Emit(new() { Session = session.Id, Kind = "failure", Text = exception.Message });
            Emit(new() { Session = session.Id, Kind = "state", Working = false });
        }
    }

    private async Task PrepareQuietly(CancellationToken cancellation = default)
    {
        try
        {
            await factory.Prepare(cancellation);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or LiveAi.PromptSessionException)
        {
        }
    }

    private AgentEvent? Map(string id, LiveAi.PromptEvent promptEvent)
        => promptEvent switch
        {
            LiveAi.PromptDeltaEvent delta => new() { Session = id, Kind = "delta", Text = delta.Text },
            LiveAi.PromptMessageEvent message => new() { Session = id, Kind = "message", Text = message.Text },
            LiveAi.PromptInputEvent input => new() { Session = id, Kind = "input", Text = input.Text },
            LiveAi.PromptToolCallEvent call => new() { Session = id, Kind = "toolCall", Id = call.Id, Name = call.Name, Input = call.Input, Text = AutoSystem.PromptEventText.Describe(call) },
            LiveAi.PromptToolResultEvent result => new() { Session = id, Kind = "toolResult", Id = result.Id, Output = result.Output, IsError = result.IsError },
            LiveAi.PromptFailureEvent failure => new() { Session = id, Kind = "failure", Text = failure.Message },
            LiveAi.PromptStateEvent state => new() { Session = id, Kind = "state", Working = state.State != LiveAi.PromptSessionState.Waiting },
            LiveAi.PromptInterruptedEvent => new() { Session = id, Kind = "interrupted" },
            _ => null,
        };

    // The notes that go with a message are stored as input of their own, and so is what continues a large request.
    private bool IsHidden(AgentEvent entry)
        => entry.Kind == "input" && (entry.Text == AutoSystem.IAgentSessionFactory.ContinuationPrompt || entry.Text?.StartsWith("<system-reminder>", StringComparison.Ordinal) == true);

    private async Task<string> Wrap(Func<Task<LiveAi.IPromptSession>> start)
    {
        try
        {
            LiveAi.IPromptSession session = await start();
            Attach(session);
            return session.Id;
        }
        catch (Exception exception) when (exception is InvalidOperationException or LiveAi.PromptSessionException)
        {
            throw ScriptException.ProcessError(exception.Message);
        }
    }

    /// <inheritdoc />
    public async Task<string> Create(AutoSystem.AgentEntry? agent, CancellationToken cancellation = default)
        => await Wrap(() => factory.Create(agent, cancellation));

    /// <inheritdoc />
    public async Task Prepare(CancellationToken cancellation = default)
    {
        lock (gate)
        {
            preparing = true;
        }

        await PrepareQuietly(cancellation);
    }

    /// <inheritdoc />
    public async Task Open(string id, CancellationToken cancellation = default)
    {
        bool isOpen;
        lock (gate)
        {
            isOpen = open.ContainsKey(id);
        }

        if (!isOpen)
        {
            await Wrap(() => factory.Load(id, cancellation));
        }
    }

    /// <inheritdoc />
    public async Task Send(string id, string text, string? note = null, CancellationToken cancellation = default)
    {
        await Open(id, cancellation);
        if ((await states.Completed(cancellation)).ContainsKey(id))
        {
            await states.Reopen(id, cancellation);
        }

        try
        {
            LiveAi.PromptOptions? options = string.IsNullOrWhiteSpace(note) ? null : new() { Notes = [note] };
            await Require(id).Send(text, options, cancellation);
        }
        catch (LiveAi.PromptSessionException exception)
        {
            throw ScriptException.ProcessError(exception.Message);
        }
    }

    /// <inheritdoc />
    public async Task Interrupt(string id, CancellationToken cancellation = default)
    {
        LiveAi.IPromptSession session = Require(id);
        factory.TakeContinuation(session);
        await session.Interrupt(cancellation);
    }

    /// <inheritdoc />
    public async Task Close(string id)
    {
        LiveAi.IPromptSession? session;
        IDisposable? relay;
        lock (gate)
        {
            open.Remove(id, out session);
            relays.Remove(id, out relay);
            working.Remove(id);
        }

        relay?.Dispose();
        if (session is not null)
        {
            await session.DisposeAsync();
        }
    }

    /// <inheritdoc />
    public async Task Delete(string id, CancellationToken cancellation = default)
    {
        await Close(id);
        await factory.Delete(id, cancellation);
        await names.Set(id, null, cancellation);
        await states.Forget(id, cancellation);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentEvent>> History(string id, int limit, CancellationToken cancellation = default)
    {
        await Open(id, cancellation);
        List<LiveAi.PromptHistoryEntry> entries = await Require(id).GetHistory(cancellation).Take(limit).ToListAsync(cancellation);
        return [.. Enumerable.Reverse(entries).Select(entry => Map(id, entry.Event)).OfType<AgentEvent>().Where(entry => entry.Kind is "input" or "message" or "toolCall" or "toolResult" or "failure" && !IsHidden(entry))];
    }

    /// <inheritdoc />
    public async Task Switch(string id, AutoSystem.AgentEntry agent, CancellationToken cancellation = default)
    {
        try
        {
            await factory.Switch(Require(id), agent, cancellation);
        }
        catch (Exception exception) when (exception is InvalidOperationException or LiveAi.PromptSessionException)
        {
            throw ScriptException.ProcessError(exception.Message);
        }
    }

    /// <inheritdoc />
    public bool IsWorking(string id)
    {
        lock (gate)
        {
            return working.Contains(id);
        }
    }

    /// <inheritdoc />
    public IEventFeed<AgentEvent> Subscribe(string? session)
    {
        (string? Session, IEventFeed<AgentEvent> Feed) entry = default;
        entry = (session, new EventFeed<AgentEvent>(() =>
        {
            lock (gate)
            {
                subscribers.Remove(entry);
            }
        }));
        lock (gate)
        {
            subscribers.Add(entry);
        }

        return entry.Feed;
    }

    private sealed class Relay(Action<LiveAi.PromptEvent> action) : IObserver<LiveAi.PromptEvent>
    {
        public void OnNext(LiveAi.PromptEvent value)
            => action(value);

        public void OnError(Exception error)
        {
        }

        public void OnCompleted()
        {
        }
    }
}
