namespace Markwardt.AutoSystem;

/// <summary>Creates and reopens agent sessions with the machine's standard configuration.</summary>
public interface IAgentSessionFactory
{
    /// <summary>Gets the message that continues a request whose session just moved to high effort.</summary>
    static string ContinuationPrompt => "Continue with the request.";

    /// <summary>Lists the stored sessions of every provider an agent runs on, newest first.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<PromptSessionInfo>> List(CancellationToken cancellation = default);

    /// <summary>Starts a session for the default agent ahead of the next request, so that the request does not wait for the agent's process to start. <see cref="Create" /> hands it out. Does nothing when one waits already or there is no agent.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Prepare(CancellationToken cancellation = default);

    /// <summary>Makes a session run at high effort from now on, also after it is reopened.</summary>
    /// <param name="session">The session.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Escalate(IPromptSession session, CancellationToken cancellation = default);

    /// <summary>Takes the continuation a session asked for with <c>large_task</c>: sets it to high effort and returns true, once, after which the caller sends <see cref="ContinuationPrompt" />.</summary>
    /// <param name="session">The session, whose turn has ended.</param>
    bool TakeContinuation(IPromptSession session);

    /// <summary>Creates a new session.</summary>
    /// <param name="agent">The agent that runs it, or null for the default agent.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IPromptSession> Create(AgentEntry? agent = null, CancellationToken cancellation = default);

    /// <summary>Reopens a stored session with the agent it last ran with; when that agent is gone, with the default agent, or another agent of the provider the session was made by.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IPromptSession> Load(string id, CancellationToken cancellation = default);

    /// <summary>Gets the agent a session runs with, or the default agent when that is not known, or null when there are no agents.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<AgentEntry?> GetAgent(string id, CancellationToken cancellation = default);

    /// <summary>Makes an open session run with another agent from now on. The agent has to run on the provider of the session, since a conversation cannot move to another tool.</summary>
    /// <param name="session">The session.</param>
    /// <param name="agent">The agent.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <exception cref="InvalidOperationException">The agent runs on another provider.</exception>
    Task Switch(IPromptSession session, AgentEntry agent, CancellationToken cancellation = default);

    /// <summary>Deletes a stored session.</summary>
    /// <param name="id">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Delete(string id, CancellationToken cancellation = default);

    /// <summary>Applies the standard configuration to a session.</summary>
    /// <param name="session">The session.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Configure(IPromptSession session, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class AgentSessionFactory(
    IAgentProviders providers,
    IAgentStore agents,
    IAgentCredentials credentials,
    ISessionAgents sessionAgents,
    IQuestionAsker questions,
    IAppTools appTools,
    ISessionStates states,
    IContextFolder context,
    IAgentExtensions? extensions = null,
    IReadOnlyList<IAgentToolSource>? sources = null,
    ISnapshots? snapshots = null) : IAgentSessionFactory
{
    private readonly ConcurrentDictionary<string, Lazy<IPromptProvider>> tools = new();
    private readonly ConcurrentDictionary<string, bool> continuations = new();
    private readonly SemaphoreSlim spareGate = new(1, 1);
    private (IPromptSession Session, AgentEntry Agent, string? ApiKey, string Added)? spare;

    /// <inheritdoc />
    public async Task<IReadOnlyList<PromptSessionInfo>> List(CancellationToken cancellation = default)
    {
        Dictionary<string, PromptSessionInfo> found = [];
        foreach (IAgentProvider provider in await UsedProviders(cancellation))
        {
            foreach (PromptSessionInfo info in await Tool(provider).List(cancellation))
            {
                found.TryAdd(info.Id, info);
            }
        }

        if (await states.Spare(cancellation) is string waiting)
        {
            found.Remove(waiting);
        }

        return [.. found.Values.OrderByDescending(info => info.Created ?? DateTimeOffset.MinValue)];
    }

    /// <inheritdoc />
    public async Task<IPromptSession> Create(AgentEntry? agent = null, CancellationToken cancellation = default)
    {
        AgentEntry entry = agent ?? await agents.GetDefault(cancellation) ?? throw new InvalidOperationException("No agent has been set up yet.");
        return await TakeSpare(entry, cancellation) ?? await Start(entry, cancellation);
    }

    /// <inheritdoc />
    public async Task Prepare(CancellationToken cancellation = default)
    {
        await spareGate.WaitAsync(cancellation);
        try
        {
            AgentEntry? entry = await agents.GetDefault(cancellation);
            if (spare is { } waiting && entry is not null && await IsFor(waiting, entry, cancellation))
            {
                return;
            }

            // Also removes the spare a previous run of the program left behind.
            if (await states.Spare(cancellation) is string stale)
            {
                if (spare is { } old)
                {
                    await old.Session.DisposeAsync();
                    spare = null;
                }

                await Delete(stale, cancellation);
                await states.SetSpare(null, cancellation);
            }

            if (entry is null)
            {
                return;
            }

            // Read before the session is configured, so that a change made meanwhile replaces the spare.
            string added = await Added(cancellation);
            IPromptSession session = await Start(entry, cancellation);
            await states.SetSpare(session.Id, cancellation);
            try
            {
                // Reading the context starts the agent's process without asking the model anything.
                await session.GetContext(cancellation);
            }
            catch (Exception exception) when (exception is PromptSessionException or NotSupportedException)
            {
            }

            spare = (session, entry, await credentials.GetApiKey(entry.ProviderId, cancellation), added);
        }
        finally
        {
            spareGate.Release();
        }
    }

    /// <inheritdoc />
    public async Task Escalate(IPromptSession session, CancellationToken cancellation = default)
    {
        await states.Escalate(session.Id, cancellation);
        SetEffort(session, true);
    }

    /// <inheritdoc />
    public bool TakeContinuation(IPromptSession session)
    {
        if (!continuations.TryRemove(session.Id, out _))
        {
            return false;
        }

        SetEffort(session, true);
        return true;
    }

    /// <inheritdoc />
    public async Task<IPromptSession> Load(string id, CancellationToken cancellation = default)
    {
        AgentEntry? remembered = await GetRemembered(id, cancellation);
        List<AgentEntry> ordered = [];
        if (remembered is not null)
        {
            ordered.Add(remembered);
        }

        if (await agents.GetDefault(cancellation) is AgentEntry fallback)
        {
            ordered.Add(fallback);
        }

        ordered.AddRange(await agents.List(cancellation));
        List<AgentEntry> candidates = [.. ordered.DistinctBy(entry => entry.ProviderId)];
        if (candidates.Count == 0)
        {
            throw new InvalidOperationException("No agent has been set up yet.");
        }

        await context.Prepare(cancellation);
        PromptSessionException? failure = null;
        foreach (AgentEntry entry in candidates)
        {
            try
            {
                IAgentProvider provider = Provider(entry);
                string? apiKey = await credentials.GetApiKey(provider.Id, cancellation);
                PromptModel model = await ChooseModel(provider, entry, apiKey, cancellation);
                IPromptSession session = await Tool(provider).Load(id, new PromptSessionOptions { ApiKey = apiKey, Model = model }, cancellation);
                ApplySettings(provider, session, model, entry, await states.IsEscalated(id, cancellation));
                await Configure(session, cancellation);
                if (remembered?.Id != entry.Id)
                {
                    await sessionAgents.Set(id, entry.Id, cancellation);
                }

                return session;
            }
            catch (PromptSessionException exception)
            {
                failure = exception;
            }
        }

        throw failure ?? new PromptSessionNotFoundException(id);
    }

    /// <inheritdoc />
    public async Task<AgentEntry?> GetAgent(string id, CancellationToken cancellation = default)
        => await GetRemembered(id, cancellation) ?? await agents.GetDefault(cancellation);

    /// <inheritdoc />
    public async Task Switch(IPromptSession session, AgentEntry agent, CancellationToken cancellation = default)
    {
        IAgentProvider provider = Provider(agent);
        if (!ReferenceEquals(session.Provider, Tool(provider)))
        {
            throw new InvalidOperationException($"{agent.Name} runs on {provider.DisplayName}, which cannot continue a conversation of another provider.");
        }

        string? apiKey = await credentials.GetApiKey(provider.Id, cancellation);
        PromptModel model = await ChooseModel(provider, agent, apiKey, cancellation);
        session.Configuration.Model = model;
        ApplySettings(provider, session, model, agent, await states.IsEscalated(session.Id, cancellation));
        await sessionAgents.Set(session.Id, agent.Id, cancellation);
    }

    /// <inheritdoc />
    public async Task Delete(string id, CancellationToken cancellation = default)
    {
        foreach (IAgentProvider provider in await UsedProviders(cancellation))
        {
            try
            {
                await Tool(provider).Delete(id, cancellation);
            }
            catch (PromptSessionException)
            {
            }
        }

        await sessionAgents.Set(id, null, cancellation);
    }

    /// <inheritdoc />
    public async Task Configure(IPromptSession session, CancellationToken cancellation = default)
    {
        IPromptSessionConfiguration configuration = session.Configuration;
        string added = extensions is null ? string.Empty : await extensions.Instructions(cancellation);
        configuration.Instructions = $"{MachineManual.Text}\n\n{context.Instructions}{(added.Length == 0 ? "" : "\n\n" + added)}";
        configuration.EnableShell = true;
        configuration.Workspace = IStore.FromDisk("/", sandbox: false);
        configuration.IsPersistent = true;
        configuration.Asker = (question, token) => questions.Ask(question, session.Id, token);
        configuration.Tools.Clear();
        foreach (PromptTool tool in appTools.Create())
        {
            configuration.Tools.Add(tool);
        }

        configuration.Tools.Add(PromptTool.Create<CompleteSessionInput, CompleteSessionOutput>(
            "complete_session",
            "Marks this session completed, which moves it to the user's list of completed sessions and closes it. Call it as soon as a one-off action (changing a setting such as the resolution, opening an application or a folder, a quick lookup, one change) is done and nothing more is expected from the user, then give your short final reply. Do not call it while the user is conversing with you or you await an answer.",
            async (_, cancellation) =>
            {
                if (continuations.ContainsKey(session.Id))
                {
                    return new CompleteSessionOutput(false);
                }

                await states.Complete(session.Id, cancellation);
                return new CompleteSessionOutput(true);
            }));
        configuration.Tools.Add(PromptTool.Create<LargeTaskInput, LargeTaskOutput>(
            "large_task",
            "Gives you more time to think for work that is large or complex. Call it first, before doing anything else, when the request means writing or changing scripts, code or configuration files, installing or removing software, finding the cause of a fault, or anything that needs a plan or more than a few steps. Do not call it for quick, simple requests: opening an application or a folder, changing the volume, wallpaper, a monitor or the network, closing or arranging windows, or answering a question.",
            async (_, cancellation) => await StartLargeTask(session, cancellation)));
        foreach (PromptTool tool in (sources ?? []).SelectMany(source => source.Create(session.Id)))
        {
            configuration.Tools.Add(tool);
        }

        foreach (PromptTool tool in extensions is null ? [] : await extensions.Tools(cancellation))
        {
            configuration.Tools.Add(tool);
        }
    }

    private async Task<IPromptSession> Start(AgentEntry entry, CancellationToken cancellation = default)
    {
        IAgentProvider provider = Provider(entry);
        string? apiKey = await credentials.GetApiKey(provider.Id, cancellation);
        PromptModel model = await ChooseModel(provider, entry, apiKey, cancellation);
        await context.Prepare(cancellation);
        IPromptSession session = await Tool(provider).Create(new PromptSessionOptions { ApiKey = apiKey, Model = model }, cancellation);
        ApplySettings(provider, session, model, entry, false);
        await Configure(session, cancellation);
        await sessionAgents.Set(session.Id, entry.Id, cancellation);
        return session;
    }

    private async Task<IPromptSession?> TakeSpare(AgentEntry entry, CancellationToken cancellation = default)
    {
        await spareGate.WaitAsync(cancellation);
        try
        {
            if (spare is not { } waiting || !await IsFor(waiting, entry, cancellation))
            {
                return null;
            }

            spare = null;
            await states.SetSpare(null, cancellation);
            return waiting.Session;
        }
        finally
        {
            spareGate.Release();
        }
    }

    // What a session is given besides its agent; a spare that was configured with something else is out of date.
    private async Task<string> Added(CancellationToken cancellation = default)
        => $"{context.Instructions}\n{(extensions is null ? string.Empty : await extensions.Stamp(cancellation))}";

    private async Task<bool> IsFor((IPromptSession Session, AgentEntry Agent, string? ApiKey, string Added) waiting, AgentEntry entry, CancellationToken cancellation = default)
        => waiting.Agent.Id == entry.Id
            && waiting.Agent.ProviderId == entry.ProviderId
            && waiting.Agent.ModelId == entry.ModelId
            && waiting.Agent.Settings.OrderBy(setting => setting.Key, StringComparer.Ordinal).SequenceEqual(entry.Settings.OrderBy(setting => setting.Key, StringComparer.Ordinal))
            && waiting.ApiKey == await credentials.GetApiKey(entry.ProviderId, cancellation)
            && waiting.Added == await Added(cancellation);

    private async Task<LargeTaskOutput> StartLargeTask(IPromptSession session, CancellationToken cancellation = default)
    {
        // Large work is what breaks things, so the system as it is now is kept to go back to.
        if (snapshots is not null)
        {
            await snapshots.Take("large work", session.Id, cancellation);
        }

        if (await states.IsEscalated(session.Id, cancellation))
        {
            return new LargeTaskOutput("Go on with the work.");
        }

        // Recorded whatever the model, since it is also what has the system saved before more work of this session.
        await states.Escalate(session.Id, cancellation);
        if (!HasEffortTiers(session.Configuration.Model))
        {
            return new LargeTaskOutput("Go on with the work.");
        }

        continuations[session.Id] = true;
        return new LargeTaskOutput("Stop here: reply with one short sentence that says what you are going to do, and do not call complete_session. You are told to continue right after, with more time to think.");
    }

    private bool HasEffortTiers(PromptModel? model)
        => model?.Settings?.Any(setting => setting.Id == "effort" && setting.Accepts("low") && setting.Accepts("high")) == true;

    private void SetEffort(IPromptSession session, bool high)
    {
        if (HasEffortTiers(session.Configuration.Model))
        {
            session.Configuration.ModelSettings["effort"] = high ? "high" : "low";
        }
    }

    private void ApplySettings(IAgentProvider provider, IPromptSession session, PromptModel model, AgentEntry entry, bool escalated)
    {
        foreach (PromptModelSetting setting in model.Settings ?? [])
        {
            if (entry.Settings.TryGetValue(setting.Id, out string? value) && setting.Accepts(value))
            {
                session.Configuration.ModelSettings[setting.Id] = value;
            }
            else if (provider.PreferredSettings.TryGetValue(setting.Id, out string? preferred) && setting.Accepts(preferred))
            {
                session.Configuration.ModelSettings[setting.Id] = preferred;
            }
        }

        // The effort follows the size of the work, whatever the agent's settings say.
        SetEffort(session, escalated);
    }

    private IPromptProvider Tool(IAgentProvider provider)
        => tools.GetOrAdd(provider.Id, _ => new Lazy<IPromptProvider>(provider.CreateProvider)).Value;

    private IAgentProvider Provider(AgentEntry entry)
        => providers.Find(entry.ProviderId) ?? throw new InvalidOperationException($"The provider of {entry.Name} is not available.");

    private async Task<IReadOnlyList<IAgentProvider>> UsedProviders(CancellationToken cancellation)
        => [.. (await agents.List(cancellation)).Select(entry => providers.Find(entry.ProviderId)).OfType<IAgentProvider>().DistinctBy(provider => provider.Id)];

    private async Task<AgentEntry?> GetRemembered(string id, CancellationToken cancellation)
        => await agents.Get(await sessionAgents.Get(id, cancellation), cancellation);

    private async Task<PromptModel> ChooseModel(IAgentProvider provider, AgentEntry entry, string? apiKey, CancellationToken cancellation)
    {
        IReadOnlyList<PromptModel> models = await Tool(provider).GetModels(apiKey, cancellation);
        return models.FirstOrDefault(model => model.Id == entry.ModelId)
            ?? (provider.DefaultModel is null ? null : models.FirstOrDefault(model => model.Id == provider.DefaultModel))
            ?? models.FirstOrDefault()
            ?? throw new InvalidOperationException($"{provider.DisplayName} offers no model to run.");
    }
}
