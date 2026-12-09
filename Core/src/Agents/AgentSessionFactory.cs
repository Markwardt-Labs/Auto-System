namespace Markwardt.AutoSystem;

/// <summary>Creates and reopens agent sessions with the machine's standard configuration.</summary>
public interface IAgentSessionFactory
{
    /// <summary>Lists the stored sessions of every provider an agent runs on, newest first.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<PromptSessionInfo>> List(CancellationToken cancellation = default);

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
    void Configure(IPromptSession session);
}

/// <inheritdoc />
public sealed class AgentSessionFactory(
    IAgentProviders providers,
    IAgentStore agents,
    IAgentCredentials credentials,
    ISessionAgents sessionAgents,
    IQuestionQueue questions,
    IAppTools appTools,
    ISessionStates states,
    IContextFolder context) : IAgentSessionFactory
{
    private readonly Dictionary<string, IPromptProvider> tools = [];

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

        return [.. found.Values.OrderByDescending(info => info.Created ?? DateTimeOffset.MinValue)];
    }

    /// <inheritdoc />
    public async Task<IPromptSession> Create(AgentEntry? agent = null, CancellationToken cancellation = default)
    {
        AgentEntry entry = agent ?? await agents.GetDefault(cancellation) ?? throw new InvalidOperationException("No agent has been set up yet.");
        IAgentProvider provider = Provider(entry);
        string? apiKey = await credentials.GetApiKey(provider.Id, cancellation);
        PromptModel model = await ChooseModel(provider, entry, apiKey, cancellation);
        await context.Prepare(cancellation);
        IPromptSession session = await Tool(provider).Create(new PromptSessionOptions { ApiKey = apiKey, Model = model }, cancellation);
        ApplySettings(provider, session, model, entry);
        Configure(session);
        await sessionAgents.Set(session.Id, entry.Id, cancellation);
        return session;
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
                ApplySettings(provider, session, model, entry);
                Configure(session);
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
        ApplySettings(provider, session, model, agent);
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
    public void Configure(IPromptSession session)
    {
        IPromptSessionConfiguration configuration = session.Configuration;
        configuration.Instructions = $"{MachineManual.Text}\n\n{context.Instructions}";
        configuration.EnableShell = true;
        configuration.Workspace = IStore.FromDisk("/", sandbox: false);
        configuration.IsPersistent = true;
        configuration.Asker = questions.Ask;
        configuration.Tools.Clear();
        foreach (PromptTool tool in appTools.Create())
        {
            configuration.Tools.Add(tool);
        }

        configuration.Tools.Add(PromptTool.Create<CompleteSessionInput, CompleteSessionOutput>(
            "complete_session",
            "Marks this session completed, which moves it to the user's list of completed sessions and closes it. Call it as soon as a one-off action (changing a setting such as the resolution, opening an application or a folder, a quick lookup, one change) is done and verified and nothing more is expected from the user, then give your short final reply. Do not call it while the user is conversing with you or you await an answer.",
            async (_, cancellation) =>
            {
                await states.Complete(session.Id, cancellation);
                return new CompleteSessionOutput(true);
            }));
    }

    private void ApplySettings(IAgentProvider provider, IPromptSession session, PromptModel model, AgentEntry entry)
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
    }

    private IPromptProvider Tool(IAgentProvider provider)
    {
        if (!tools.TryGetValue(provider.Id, out IPromptProvider? tool))
        {
            tools[provider.Id] = tool = provider.CreateProvider();
        }

        return tool;
    }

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
