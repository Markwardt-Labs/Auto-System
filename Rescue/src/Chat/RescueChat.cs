namespace Markwardt.AutoSystem.Rescue;

/// <summary>Starts conversations with agents.</summary>
internal interface IRescueChat
{
    /// <summary>Starts a new conversation.</summary>
    /// <param name="agent">The agent to talk to.</param>
    /// <param name="cancellation">Cancels the start.</param>
    /// <exception cref="InvalidOperationException">The agent cannot be started.</exception>
    Task<IRescueConversation> Open(AgentEntry agent, CancellationToken cancellation = default);

    /// <summary>Deletes the conversations that an app that was killed left behind.</summary>
    /// <param name="cancellation">Cancels the work.</param>
    Task Clean(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RescueChat(IRescueConsole console, IAgentProviders providers, IAgentCredentials credentials, IAgentStore agents, RescuePaths paths) : IRescueChat
{
    /// <inheritdoc />
    public async Task<IRescueConversation> Open(AgentEntry agent, CancellationToken cancellation = default)
    {
        IAgentProvider provider = providers.Find(agent.ProviderId) ?? throw new InvalidOperationException($"The provider of {agent.Name} is not available.");
        Directory.CreateDirectory(paths.Sessions);
        IPromptProvider tool = provider.CreateIsolatedProvider(paths.Sessions);
        string? key = await credentials.GetApiKey(provider.Id, cancellation);
        IReadOnlyList<PromptModel> models = await tool.GetModels(key, cancellation);
        PromptModel model = models.FirstOrDefault(model => model.Id == agent.ModelId)
            ?? models.FirstOrDefault(model => model.Id == provider.DefaultModel)
            ?? models.FirstOrDefault()
            ?? throw new InvalidOperationException($"{provider.DisplayName} offers no model. Check the sign-in and the network.");
        IPromptSession session = await tool.Create(new PromptSessionOptions { ApiKey = key, Model = model }, cancellation);
        foreach (PromptModelSetting setting in model.Settings ?? [])
        {
            // A repair is worth thinking about, whatever the agent is set to for everyday requests.
            if (setting.Id == "effort" && setting.Accepts("high"))
            {
                session.Configuration.ModelSettings[setting.Id] = "high";
            }
            else if (agent.Settings.TryGetValue(setting.Id, out string? value) && setting.Accepts(value))
            {
                session.Configuration.ModelSettings[setting.Id] = value;
            }
            else if (provider.PreferredSettings.TryGetValue(setting.Id, out string? preferred) && setting.Accepts(preferred))
            {
                session.Configuration.ModelSettings[setting.Id] = preferred;
            }
        }

        return new RescueConversation(console, tool, session);
    }

    /// <inheritdoc />
    public async Task Clean(CancellationToken cancellation = default)
    {
        if (!Directory.Exists(paths.Sessions))
        {
            return;
        }

        foreach (IAgentProvider provider in (await agents.List(cancellation)).Select(agent => providers.Find(agent.ProviderId)).OfType<IAgentProvider>().Distinct())
        {
            try
            {
                IPromptProvider tool = provider.CreateIsolatedProvider(paths.Sessions);
                foreach (PromptSessionInfo session in await tool.List(cancellation))
                {
                    await tool.Delete(session.Id, cancellation);
                }
            }
            catch (Exception exception) when (exception is PromptSessionException or IOException or InvalidOperationException)
            {
            }
        }
    }
}
