namespace Markwardt.AutoSystem;

/// <summary>The objects a program needs to run agent sessions on this machine, the same for the shell and the agent service.</summary>
public sealed class AgentStack : IAsyncDisposable
{
    /// <summary>Builds the objects over the machine's files.</summary>
    /// <param name="paths">Where the files are.</param>
    /// <param name="runner">Runs programs.</param>
    /// <param name="launcher">Starts applications for the agent.</param>
    /// <param name="asker">Puts the questions of agents to the user.</param>
    /// <param name="clock">The clock.</param>
    public AgentStack(AutoSystemPaths paths, IProcessRunner runner, IAppLauncher launcher, IQuestionAsker asker, TimeProvider clock)
    {
        HttpClient ollama = new() { Timeout = Timeout.InfiniteTimeSpan };
        Providers = new AgentProviders([new ClaudeProvider(runner), new CodexProvider(runner), new LocalProvider(runner, new Ollama(ollama), LocalModel.Recommend(new SystemMemory().TotalBytes))]);
        Credentials = new AgentCredentials(new AgentSettingsStore(paths));
        Agents = new AgentStore(paths);
        SessionAgents = new SessionAgents(paths);
        SessionStates = new SessionStates(paths, clock);
        SessionNames = new SessionNames(paths);
        Context = new ContextFolder(paths, Providers, Agents);
        Standing = new StandingRequests(paths, clock);
        Snapshots = new Snapshots(runner);
        Sessions = new AgentSessionFactory(Providers, Agents, Credentials, SessionAgents, asker, new AppTools(launcher), SessionStates, Context, new AgentExtensions(paths, runner), [new StandingTools(Standing), new BrowserTools(browser = new AgentBrowser(launcher))], Snapshots);
    }

    private readonly IAgentBrowser browser;

    /// <summary>Gets the providers an agent can run on.</summary>
    public IAgentProviders Providers { get; }

    /// <summary>Gets the API keys and sign-in state per provider.</summary>
    public IAgentCredentials Credentials { get; }

    /// <summary>Gets the agents of the machine.</summary>
    public IAgentStore Agents { get; }

    /// <summary>Gets which agent each session runs with.</summary>
    public ISessionAgents SessionAgents { get; }

    /// <summary>Gets which sessions are completed.</summary>
    public ISessionStates SessionStates { get; }

    /// <summary>Gets the names of the sessions.</summary>
    public ISessionNames SessionNames { get; }

    /// <summary>Gets the folder of the agent's notes and instructions.</summary>
    public IContextFolder Context { get; }

    /// <summary>Gets the requests the agent is asked again by itself.</summary>
    public IStandingRequests Standing { get; }

    /// <summary>Gets the saved states of the system.</summary>
    public ISnapshots Snapshots { get; }

    /// <summary>Gets the factory of agent sessions.</summary>
    public IAgentSessionFactory Sessions { get; }

    /// <summary>Lets go of what lasts beyond the program, such as the session of the agent's browser.</summary>
    public ValueTask DisposeAsync()
        => browser.DisposeAsync();
}
