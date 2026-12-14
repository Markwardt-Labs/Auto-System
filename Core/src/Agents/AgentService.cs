namespace Markwardt.AutoSystem;

/// <summary>The agent sessions of the machine and the questions of their agents, for every user interface: the shell, the rescue app and the command line.</summary>
public interface IAgentService : IAsyncDisposable
{
    /// <summary>Gets the message that takes up work again that a restart cut off.</summary>
    static string ResumePrompt => "The agent service was restarted while you were working on the last request, so your turn was cut off. Check what has already been done and finish the request. Do not repeat what has already taken effect: if the request was to restart or shut down the computer or a service, that is done.";

    /// <summary>Raised with everything that happens in the open sessions.</summary>
    event Action<AgentEvent>? Activity;

    /// <summary>Raised with the session identifier when a session was created, renamed, completed, reopened or deleted.</summary>
    event Action<string>? SessionChanged;

    /// <summary>Raised with the pending questions when a question was added or removed.</summary>
    event Action<IReadOnlyList<PendingQuestion>>? QuestionsChanged;

    /// <summary>Lists the stored sessions, newest first.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<SessionSummary>> List(CancellationToken cancellation = default);

    /// <summary>Creates a session and keeps it open.</summary>
    /// <param name="agentId">The agent that runs it, or null for the default agent.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The session identifier.</returns>
    Task<string> Create(string? agentId = null, CancellationToken cancellation = default);

    /// <summary>Starts a session ahead of the next request, and again whenever an agent finishes, so that a request does not wait for the agent's process to start.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Prepare(CancellationToken cancellation = default);

    /// <summary>Opens a stored session unless it is open.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The agent it runs with, or null.</returns>
    Task<AgentEntry?> Open(string id, CancellationToken cancellation = default);

    /// <summary>Gets the agent a session runs with, or the default agent when that is not known, or null when there are no agents.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<AgentEntry?> GetAgent(string id, CancellationToken cancellation = default);

    /// <summary>Reads the newest events of a session, oldest first.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="limit">The most events to read.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<AgentEvent>> History(string id, int limit, CancellationToken cancellation = default);

    /// <summary>Reads the newest of what was said in a session, without the tools that were used, oldest first: <c>input</c>, <c>message</c>
    /// and <c>failure</c> events.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="limit">The most events to read.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<AgentEvent>> Conversation(string id, int limit, CancellationToken cancellation = default);

    /// <summary>Sends a message, opening the session and reopening it when it was completed.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="text">The message.</param>
    /// <param name="note">What the agent is told with the message that is not part of it, or null.</param>
    /// <param name="attachments">Paths of files that go with the message, such as a screenshot, or null.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Send(string id, string text, string? note = null, IReadOnlyList<string>? attachments = null, CancellationToken cancellation = default);

    /// <summary>Gives the last message of a session to another agent: in the same conversation when that agent runs on the same provider, else in a new session, and the old one is completed.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="agentId">The agent that takes the message.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The session that has the message.</returns>
    Task<string> Retry(string id, string agentId, CancellationToken cancellation = default);

    /// <summary>Interrupts the agent of an open session.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Interrupt(string id, CancellationToken cancellation = default);

    /// <summary>Stops keeping a session open; it stays stored.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Close(string id, CancellationToken cancellation = default);

    /// <summary>Deletes a session with its name and completion state.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Delete(string id, CancellationToken cancellation = default);

    /// <summary>Names a session; a blank name removes the name.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="name">The name.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Rename(string id, string? name, CancellationToken cancellation = default);

    /// <summary>Marks a session completed.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Complete(string id, CancellationToken cancellation = default);

    /// <summary>Marks a session as not completed.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Reopen(string id, CancellationToken cancellation = default);

    /// <summary>Lists the sessions that were completed longer ago than the given age.</summary>
    /// <param name="age">The age.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<string>> Expired(TimeSpan age, CancellationToken cancellation = default);

    /// <summary>Makes an open session run with another agent of the same provider.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="agentId">The agent identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task SwitchAgent(string id, string agentId, CancellationToken cancellation = default);

    /// <summary>Tells whether the agent of an open session is working, as far as this object knows.</summary>
    /// <param name="id">The session identifier.</param>
    bool IsWorking(string id);

    /// <summary>Gets the questions waiting for an answer, oldest first.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<PendingQuestion>> Questions(CancellationToken cancellation = default);

    /// <summary>Answers a pending question.</summary>
    /// <param name="question">The question's identifier.</param>
    /// <param name="answer">The answer.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>Whether there was such a question.</returns>
    Task<bool> Answer(int question, string answer, CancellationToken cancellation = default);
}

/// <summary>Runs the sessions in this program. A conversation goes on while nothing looks at it, and its events are passed to whoever listens.</summary>
public sealed class AgentService : IAgentService
{
    /// <summary>Builds the service over the machine's stores.</summary>
    /// <param name="factory">Creates and loads sessions.</param>
    /// <param name="names">Remembers the names of sessions.</param>
    /// <param name="states">Remembers which sessions are completed.</param>
    /// <param name="agents">The agents of the machine.</param>
    /// <param name="questions">The questions of the agents.</param>
    /// <param name="turns">Where the sessions at work are recorded so that <see cref="Start" /> can take their work up again, or null to record nothing.</param>
    /// <param name="desktop">Brings in the display variables before an agent is started, or null when the program has them.</param>
    /// <param name="snapshots">Saves the system before more work of a session that does large work, or null.</param>
    public AgentService(IAgentSessionFactory factory, ISessionNames names, ISessionStates states, IAgentStore agents, IQuestionQueue questions, ITurnStore? turns = null, IDesktopEnvironment? desktop = null, ISnapshots? snapshots = null)
    {
        this.snapshots = snapshots;
        this.factory = factory;
        this.names = names;
        this.states = states;
        this.agents = agents;
        this.questions = questions;
        this.turns = turns;
        this.desktop = desktop;
        states.Changed += OnStateChanged;
        questions.Changed += OnQuestionsChanged;
        questions.AnsweredLater += OnAnsweredLater;
    }

    private readonly IAgentSessionFactory factory;
    private readonly ISessionNames names;
    private readonly ISessionStates states;
    private readonly IAgentStore agents;
    private readonly IQuestionQueue questions;
    private readonly ITurnStore? turns;
    private readonly IDesktopEnvironment? desktop;
    private readonly ISnapshots? snapshots;
    private readonly FailureReasons reasons = new();
    private readonly Dictionary<string, string> steps = [];
    private readonly Dictionary<string, (string Text, string? Note, IReadOnlyList<string>? Attachments)> sent = [];
    private readonly long mostAttached = 20_000_000;
    private readonly int mostResumes = 3;
    private readonly Lock gate = new();
    private readonly SemaphoreSlim opening = new(1, 1);
    private readonly Dictionary<string, IPromptSession> open = [];
    private readonly Dictionary<string, IDisposable> relays = [];
    private readonly HashSet<string> working = [];
    private Task recording = Task.CompletedTask;
    private bool preparing;
    private bool stopping;

    /// <inheritdoc />
    public event Action<AgentEvent>? Activity;

    /// <inheritdoc />
    public event Action<string>? SessionChanged;

    /// <inheritdoc />
    public event Action<IReadOnlyList<PendingQuestion>>? QuestionsChanged;

    /// <summary>Takes up what an earlier run of the program left: its unanswered questions and the work it was doing.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    public async Task Start(CancellationToken cancellation = default)
    {
        await questions.Load(cancellation);
        if (turns is null)
        {
            return;
        }

        foreach ((string id, int resumes) in (await turns.All(cancellation)).ToList())
        {
            // A session that waits for an answer goes on when the answer comes.
            if (questions.Pending.Any(question => question.Session == id))
            {
                await turns.Forget(id, cancellation);
                continue;
            }

            if (resumes >= mostResumes)
            {
                await turns.Forget(id, cancellation);
                Emit(new() { Session = id, Kind = "failure", Text = "This work was cut off too often and was not taken up again." });
                continue;
            }

            await turns.Record(id, resumes + 1, cancellation);
            try
            {
                await Open(id, cancellation);
                await Require(id).Send(IAgentService.ResumePrompt, cancellation: cancellation);
                Emit(new() { Session = id, Kind = "resumed" });
            }
            catch (Exception exception) when (exception is AgentServiceException or PromptSessionException or InvalidOperationException or IOException)
            {
                await turns.Forget(id, cancellation);
                Emit(new() { Session = id, Kind = "failure", Text = "This work could not be taken up again: " + exception.Message });
            }
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SessionSummary>> List(CancellationToken cancellation = default)
    {
        IReadOnlyDictionary<string, DateTimeOffset> completed = await states.Completed(cancellation);
        List<SessionSummary> list = [];
        foreach (PromptSessionInfo info in await Guard(() => factory.List(cancellation)))
        {
            list.Add(new()
            {
                Id = info.Id,
                Name = await names.Get(info.Id, cancellation),
                Created = info.Created,
                IsStarted = info.IsStarted,
                CompletedAt = completed.TryGetValue(info.Id, out DateTimeOffset when) ? when : null,
                Working = IsWorking(info.Id),
                Step = Step(info.Id),
            });
        }

        return list;
    }

    /// <inheritdoc />
    public async Task<string> Create(string? agentId = null, CancellationToken cancellation = default)
    {
        AgentEntry? agent = agentId is null ? null : await FindAgent(agentId, cancellation);
        await ApplyDesktop(cancellation);
        IPromptSession session = await Guard(() => factory.Create(agent, cancellation));
        Keep(session);
        SessionChanged?.Invoke(session.Id);
        return session.Id;
    }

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
    public async Task<AgentEntry?> Open(string id, CancellationToken cancellation = default)
    {
        await opening.WaitAsync(cancellation);
        try
        {
            if (Find(id) is null)
            {
                await ApplyDesktop(cancellation);
                Keep(await Guard(() => factory.Load(id, cancellation)));
            }
        }
        finally
        {
            opening.Release();
        }

        return await GetAgent(id, cancellation);
    }

    /// <inheritdoc />
    public Task<AgentEntry?> GetAgent(string id, CancellationToken cancellation = default)
        => Guard(() => factory.GetAgent(id, cancellation));

    /// <inheritdoc />
    public Task<IReadOnlyList<AgentEvent>> History(string id, int limit, CancellationToken cancellation = default)
        => Newest(id, limit, entry => entry.Kind is "input" or "message" or "toolCall" or "toolResult" or "failure", cancellation);

    /// <inheritdoc />
    public Task<IReadOnlyList<AgentEvent>> Conversation(string id, int limit, CancellationToken cancellation = default)
        => Newest(id, limit, entry => entry.Kind is "input" or "message" or "failure", cancellation);

    /// <inheritdoc />
    public async Task Send(string id, string text, string? note = null, IReadOnlyList<string>? attachments = null, CancellationToken cancellation = default)
    {
        await Open(id, cancellation);
        if ((await states.Completed(cancellation)).ContainsKey(id))
        {
            await states.Reopen(id, cancellation);
        }

        (List<PromptAttachment> attached, List<string> mentioned) = await Attach(attachments ?? [], cancellation);
        List<string> notes = string.IsNullOrWhiteSpace(note) ? [] : [note];
        notes.AddRange(mentioned);
        if (await Others(id, cancellation) is string others)
        {
            notes.Add(others);
        }

        if (snapshots is not null && await states.IsEscalated(id, cancellation))
        {
            await snapshots.Take(await names.Get(id, cancellation) ?? "more work", id, cancellation);
        }

        await Record(() => turns!.Record(id, 0, cancellation));
        lock (gate)
        {
            sent[id] = (text, note, attachments);
        }

        // Not every tool reports what it was given, so the service says it, for those that did not type it.
        Emit(new() { Session = id, Kind = "input", Text = text });
        try
        {
            PromptOptions? options = notes.Count == 0 && attached.Count == 0 ? null : new() { Notes = [.. notes], Attachments = [.. attached] };
            await Require(id).Send(text, options, cancellation);
        }
        catch (Exception exception) when (exception is PromptSessionException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            await Record(() => turns!.Forget(id, cancellation));
            throw new AgentServiceException(exception.Message);
        }
    }

    /// <inheritdoc />
    public async Task<string> Retry(string id, string agentId, CancellationToken cancellation = default)
    {
        AgentEntry agent = await FindAgent(agentId, cancellation);
        (string Text, string? Note, IReadOnlyList<string>? Attachments) last;
        bool known;
        lock (gate)
        {
            known = sent.TryGetValue(id, out last);
        }

        if (!known)
        {
            string? input = (await Conversation(id, 200, cancellation)).LastOrDefault(entry => entry.Kind == "input")?.Text;
            last = (input ?? throw new AgentServiceException("The session has no message to give to another agent."), null, null);
        }

        await Open(id, cancellation);
        if ((await GetAgent(id, cancellation))?.ProviderId == agent.ProviderId)
        {
            await SwitchAgent(id, agentId, cancellation);
            await Send(id, last.Text, last.Note, last.Attachments, cancellation);
            return id;
        }

        string fresh = await Create(agentId, cancellation);
        if (await names.Get(id, cancellation) is string name)
        {
            await Rename(fresh, name, cancellation);
        }

        await Send(fresh, last.Text, last.Note, last.Attachments, cancellation);
        await Complete(id, cancellation);
        return fresh;
    }

    /// <inheritdoc />
    public async Task Interrupt(string id, CancellationToken cancellation = default)
    {
        IPromptSession session = Require(id);
        factory.TakeContinuation(session);
        await Record(() => turns!.Forget(id, cancellation));
        await session.Interrupt(cancellation);
    }

    /// <inheritdoc />
    public async Task Close(string id, CancellationToken cancellation = default)
    {
        IPromptSession? session;
        IDisposable? relay;
        lock (gate)
        {
            open.Remove(id, out session);
            relays.Remove(id, out relay);
            working.Remove(id);
            steps.Remove(id);
            sent.Remove(id);
        }

        relay?.Dispose();
        if (session is not null)
        {
            await End(session);
        }

        await Record(() => turns!.Forget(id, cancellation));
    }

    /// <inheritdoc />
    public async Task Delete(string id, CancellationToken cancellation = default)
    {
        await Close(id, cancellation);
        await Guard(async () =>
        {
            await factory.Delete(id, cancellation);
            return true;
        });
        await names.Set(id, null, cancellation);
        await states.Forget(id, cancellation);
        await questions.Withdraw(id, cancellation);
        SessionChanged?.Invoke(id);
    }

    /// <inheritdoc />
    public async Task Rename(string id, string? name, CancellationToken cancellation = default)
    {
        await names.Set(id, name, cancellation);
        SessionChanged?.Invoke(id);
    }

    /// <inheritdoc />
    public Task Complete(string id, CancellationToken cancellation = default)
        => states.Complete(id, cancellation);

    /// <inheritdoc />
    public Task Reopen(string id, CancellationToken cancellation = default)
        => states.Reopen(id, cancellation);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> Expired(TimeSpan age, CancellationToken cancellation = default)
        => states.Expired(age, cancellation);

    /// <inheritdoc />
    public async Task SwitchAgent(string id, string agentId, CancellationToken cancellation = default)
    {
        AgentEntry agent = await FindAgent(agentId, cancellation);
        IPromptSession session = Require(id);
        await Guard(async () =>
        {
            await factory.Switch(session, agent, cancellation);
            return true;
        });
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
    public Task<IReadOnlyList<PendingQuestion>> Questions(CancellationToken cancellation = default)
        => Task.FromResult(questions.Pending);

    /// <inheritdoc />
    public Task<bool> Answer(int question, string answer, CancellationToken cancellation = default)
        => questions.Answer(question, answer, cancellation);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        List<IPromptSession> sessions;
        lock (gate)
        {
            if (stopping)
            {
                return;
            }

            // What ends now was cut off, not finished, so the records and the questions stay.
            stopping = true;
            sessions = [.. open.Values];
            foreach (IDisposable relay in relays.Values)
            {
                relay.Dispose();
            }

            open.Clear();
            relays.Clear();
            working.Clear();
        }

        questions.Retain();
        states.Changed -= OnStateChanged;
        questions.Changed -= OnQuestionsChanged;
        questions.AnsweredLater -= OnAnsweredLater;
        await recording;
        foreach (IPromptSession session in sessions)
        {
            await End(session);
        }
    }

    // What is not wanted is left out before the limit, so that a session full of tool calls still shows its conversation.
    private async Task<IReadOnlyList<AgentEvent>> Newest(string id, int limit, Func<AgentEvent, bool> wanted, CancellationToken cancellation)
    {
        await Open(id, cancellation);
        List<AgentEvent> entries = await Guard(async () => await Require(id).GetHistory(cancellation)
            .Select(entry => Map(id, entry.Event))
            .OfType<AgentEvent>()
            .Where(entry => wanted(entry) && !IsHidden(entry))
            .Take(limit)
            .ToListAsync(cancellation));
        entries.Reverse();
        return entries;
    }

    // Disposing a session asynchronously waits for the work it is doing; work that is meant to stop now is ended.
    private async ValueTask End(IPromptSession session)
    {
        if (session.State == PromptSessionState.Waiting)
        {
            await session.DisposeAsync();
        }
        else
        {
            session.Dispose();
        }
    }

    private void OnStateChanged(string id)
        => SessionChanged?.Invoke(id);

    private void OnQuestionsChanged()
        => QuestionsChanged?.Invoke(questions.Pending);

    private void OnAnsweredLater(PendingQuestion question, string answer)
    {
        if (question.Session is string id)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await Send(id, answer, $"This answers the question you asked before the agent service was restarted: {question.Text}");
                }
                catch (Exception exception) when (exception is AgentServiceException or IOException)
                {
                    Emit(new() { Session = id, Kind = "failure", Text = exception.Message });
                }
            });
        }
    }

    // The records are written one after the other, in the order the things happened.
    private Task Record(Func<Task> write)
    {
        if (turns is null)
        {
            return Task.CompletedTask;
        }

        lock (gate)
        {
            recording = After(recording, write);
            return recording;
        }
    }

    private async Task After(Task previous, Func<Task> write)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        try
        {
            await write();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            // Work goes on when it cannot be recorded; it is only not taken up again after a restart.
        }
    }

    private async Task ApplyDesktop(CancellationToken cancellation)
    {
        if (desktop is not null)
        {
            await desktop.Apply(cancellation);
        }
    }

    private async Task<AgentEntry> FindAgent(string id, CancellationToken cancellation)
        => await agents.Get(id, cancellation) ?? throw new AgentServiceException($"There is no agent '{id}'") { NotFound = true };

    private async Task<TResult> Guard<TResult>(Func<Task<TResult>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or PromptSessionException)
        {
            throw new AgentServiceException(exception.Message);
        }
    }

    private IPromptSession? Find(string id)
    {
        lock (gate)
        {
            return open.GetValueOrDefault(id);
        }
    }

    private IPromptSession Require(string id)
        => Find(id) ?? throw new AgentServiceException($"The session '{id}' is not open") { NotFound = true };

    private void Keep(IPromptSession session)
    {
        lock (gate)
        {
            open[session.Id] = session;
            if (session.State != PromptSessionState.Waiting)
            {
                working.Add(session.Id);
            }

            relays[session.Id] = session.Output.Subscribe(new Relay(promptEvent => Publish(session, promptEvent)));
        }
    }

    private string? Step(string id)
    {
        lock (gate)
        {
            return working.Contains(id) ? steps.GetValueOrDefault(id) : null;
        }
    }

    // Images and text go to the agent with the message; it reads anything else itself.
    private async Task<(List<PromptAttachment> Attached, List<string> Mentioned)> Attach(IReadOnlyList<string> paths, CancellationToken cancellation)
    {
        List<PromptAttachment> attached = [];
        List<string> mentioned = [];
        foreach (string path in paths)
        {
            FileInfo file = new(path);
            if (!file.Exists && !Directory.Exists(path))
            {
                throw new AgentServiceException($"The attached file '{path}' does not exist.");
            }

            try
            {
                if (file.Exists && file.Length <= mostAttached && file.Extension.ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp")
                {
                    attached.Add(await PromptAttachment.FromFile(path, cancellation));
                    continue;
                }

                if (file.Exists && file.Length <= 100_000 && file.Extension.ToLowerInvariant() is ".txt" or ".md" or ".log" or ".json" or ".csv")
                {
                    attached.Add(await PromptAttachment.FromFile(path, cancellation));
                    continue;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The agent can read it with sudo.
            }

            mentioned.Add($"The user attached {path} to this message; read it when the request needs it.");
        }

        return (attached, mentioned);
    }

    // Sessions share the computer, so each is told what the others are doing.
    private async Task<string?> Others(string id, CancellationToken cancellation)
    {
        List<(string Id, string? Step)> others;
        lock (gate)
        {
            others = [.. working.Where(other => other != id).Order(StringComparer.Ordinal).Select(other => (other, steps.GetValueOrDefault(other)))];
        }

        if (others.Count == 0)
        {
            return null;
        }

        StringBuilder text = new("Other sessions are working on this computer right now:");
        foreach ((string other, string? step) in others)
        {
            text.Append("\n- ").Append(await names.Get(other, cancellation) ?? "unnamed session");
            if (step is not null)
            {
                text.Append(" (now: ").Append(step).Append(')');
            }
        }

        text.Append("\nYou share the package manager, files, windows, mouse and keyboard with them: do not undo or compete with their work, and wait when one of them holds a lock. This was added by the system; the user did not write it.");
        return text.ToString();
    }

    private void Publish(IPromptSession session, PromptEvent promptEvent)
    {
        string id = session.Id;
        if (promptEvent is PromptInterruptedEvent or PromptFailureEvent)
        {
            // A request that was stopped or failed does not go on by itself.
            factory.TakeContinuation(session);
        }

        if (promptEvent is PromptStateEvent state)
        {
            bool idle = state.State == PromptSessionState.Waiting;
            if (idle && factory.TakeContinuation(session))
            {
                // The agent is not done: the session stays working while the rest of the request runs at high effort.
                Emit(new() { Session = id, Kind = "escalated" });
                _ = Task.Run(() => Continue(session));
                return;
            }

            bool prepare;
            lock (gate)
            {
                if (stopping)
                {
                    return;
                }

                if (idle)
                {
                    working.Remove(id);
                    steps.Remove(id);
                }
                else
                {
                    working.Add(id);
                }

                prepare = preparing && idle;
            }

            _ = Record(() => idle ? turns!.Forget(id) : turns!.Record(id));
            if (prepare)
            {
                _ = Task.Run(() => PrepareQuietly());
            }
        }

        if (Map(id, promptEvent) is AgentEvent mapped && mapped.Kind != "input")
        {
            if (mapped.Kind == "toolCall")
            {
                lock (gate)
                {
                    steps[id] = mapped.Text ?? mapped.Name ?? "working";
                }
            }

            Emit(mapped);
        }
    }

    private void Emit(AgentEvent entry)
        => Activity?.Invoke(entry);

    private async Task Continue(IPromptSession session, CancellationToken cancellation = default)
    {
        try
        {
            await session.Send(IAgentSessionFactory.ContinuationPrompt, cancellation: cancellation);
        }
        catch (Exception exception) when (exception is InvalidOperationException or PromptSessionException)
        {
            lock (gate)
            {
                working.Remove(session.Id);
            }

            await Record(() => turns!.Forget(session.Id, cancellation));
            Emit(new() { Session = session.Id, Kind = "failure", Text = exception.Message });
            Emit(new() { Session = session.Id, Kind = "state", Working = false });
        }
    }

    private async Task PrepareQuietly(CancellationToken cancellation = default)
    {
        try
        {
            await ApplyDesktop(cancellation);
            await factory.Prepare(cancellation);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or PromptSessionException)
        {
        }
    }

    private AgentEvent? Map(string id, PromptEvent promptEvent)
        => promptEvent switch
        {
            PromptDeltaEvent delta => new() { Session = id, Kind = "delta", Text = delta.Text },
            PromptMessageEvent message => new() { Session = id, Kind = "message", Text = message.Text },
            PromptInputEvent input => new() { Session = id, Kind = "input", Text = input.Text },
            PromptToolCallEvent call => new() { Session = id, Kind = "toolCall", Id = call.Id, Name = call.Name, Input = call.Input, Text = PromptEventText.Describe(call) },
            PromptToolResultEvent result => new() { Session = id, Kind = "toolResult", Id = result.Id, Output = result.Output, IsError = result.IsError },
            PromptFailureEvent failure => new() { Session = id, Kind = "failure", Text = failure.Message, Reason = reasons.Of(failure.Message) },
            PromptStateEvent state => new() { Session = id, Kind = "state", Working = state.State != PromptSessionState.Waiting },
            PromptInterruptedEvent => new() { Session = id, Kind = "interrupted" },
            _ => null,
        };

    // The notes that go with a message are stored as input of their own, and so are the messages the service sends itself.
    private bool IsHidden(AgentEvent entry)
        => entry.Kind == "input" && (entry.Text == IAgentSessionFactory.ContinuationPrompt || entry.Text == IAgentService.ResumePrompt || entry.Text?.StartsWith("<system-reminder>", StringComparison.Ordinal) == true);

    private sealed class Relay(Action<PromptEvent> action) : IObserver<PromptEvent>
    {
        public void OnNext(PromptEvent value)
            => action(value);

        public void OnError(Exception error)
        {
        }

        public void OnCompleted()
        {
        }
    }
}
