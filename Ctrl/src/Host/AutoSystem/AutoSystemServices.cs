namespace Markwardt.ControlScript;

/// <summary>
/// The services of the Auto System core library that the system namespaces of scripts (agents, setup, terminals of the shell) are built on, created once per runtime and only when a script first needs them.
/// </summary>
internal interface IAutoSystemServices
{
    /// <summary>
    /// Gets where the system keeps its files.
    /// </summary>
    AutoSystem.AutoSystemPaths Paths { get; }

    /// <summary>
    /// Gets the process runner of the core library.
    /// </summary>
    AutoSystem.IProcessRunner Runner { get; }

    /// <summary>
    /// Gets the launcher of graphical applications.
    /// </summary>
    AutoSystem.IAppLauncher Launcher { get; }

    /// <summary>
    /// Gets the questions the agent asks the user.
    /// </summary>
    AutoSystem.IQuestionQueue Questions { get; }

    /// <summary>
    /// Gets the providers an agent can run on.
    /// </summary>
    AutoSystem.IAgentProviders Providers { get; }

    /// <summary>
    /// Gets the API keys and sign-in state per provider.
    /// </summary>
    AutoSystem.IAgentCredentials Credentials { get; }

    /// <summary>
    /// Gets the models each provider offers.
    /// </summary>
    AutoSystem.IAgentModels Models { get; }

    /// <summary>
    /// Gets the agents of the machine.
    /// </summary>
    AutoSystem.IAgentStore Agents { get; }

    /// <summary>
    /// Gets which agent each session runs with.
    /// </summary>
    AutoSystem.ISessionAgents SessionAgents { get; }

    /// <summary>
    /// Gets which sessions are completed.
    /// </summary>
    AutoSystem.ISessionStates SessionStates { get; }

    /// <summary>
    /// Gets the names of the sessions.
    /// </summary>
    AutoSystem.ISessionNames SessionNames { get; }

    /// <summary>
    /// Gets the folder of the agent's notes and instructions.
    /// </summary>
    AutoSystem.IContextFolder Context { get; }

    /// <summary>
    /// Gets the factory of agent sessions.
    /// </summary>
    AutoSystem.IAgentSessionFactory Sessions { get; }

    /// <summary>
    /// Gets the network manager.
    /// </summary>
    AutoSystem.INetworkManager Network { get; }

    /// <summary>
    /// Gets the power controller.
    /// </summary>
    AutoSystem.IPowerController Power { get; }

    /// <summary>
    /// Gets the setup orchestrator.
    /// </summary>
    AutoSystem.ISetupOrchestrator Orchestrator { get; }

    /// <summary>
    /// Gets the background installer of the browser.
    /// </summary>
    AutoSystem.IBrowserProvisioner Provisioner { get; }

    /// <summary>
    /// Gets the agent sign-in service.
    /// </summary>
    AutoSystem.ISignInService SignIn { get; }

    /// <summary>
    /// Gets the factory of the agent creation flow.
    /// </summary>
    AutoSystem.IAgentSetup.IFactory Setups { get; }

    /// <summary>
    /// Gets the first run state machine.
    /// </summary>
    AutoSystem.IFirstRun FirstRun { get; }

    /// <summary>
    /// Gets the compositor client of the core library.
    /// </summary>
    AutoSystem.ICompositorClient Compositor { get; }
}

/// <inheritdoc />
internal sealed class AutoSystemServices : IAutoSystemServices
{
    /// <summary>
    /// Builds the object graph the way the Avalonia shell did, from the process environment.
    /// </summary>
    public AutoSystemServices()
    {
        Paths = AutoSystem.AutoSystemPaths.FromEnvironment();
        Runner = new AutoSystem.ProcessRunner();
        Compositor = new AutoSystem.CompositorClient();
        string? appsUser = Environment.GetEnvironmentVariable("AUTOSYS_APPS_USER");
        Launcher = new AutoSystem.AppLauncher(Runner, () => LaunchOptions(appsUser));
        Questions = new AutoSystem.QuestionQueue();
        HttpClient ollamaHttp = new() { Timeout = Timeout.InfiniteTimeSpan };
        AutoSystem.IOllama ollama = new AutoSystem.Ollama(ollamaHttp);
        Providers = new AutoSystem.AgentProviders([new AutoSystem.ClaudeProvider(Runner), new AutoSystem.CodexProvider(Runner), new AutoSystem.LocalProvider(Runner, ollama, AutoSystem.LocalModel.Recommend(new AutoSystem.SystemMemory().TotalBytes))]);
        Credentials = new AutoSystem.AgentCredentials(new AutoSystem.AgentSettingsStore(Paths));
        Models = new AutoSystem.AgentModels(Credentials);
        Agents = new AutoSystem.AgentStore(Paths);
        SessionAgents = new AutoSystem.SessionAgents(Paths);
        TimeProvider clock = TimeProvider.System;
        SessionStates = new AutoSystem.SessionStates(Paths, clock);
        SessionNames = new AutoSystem.SessionNames(Paths);
        Context = new AutoSystem.ContextFolder(Paths, Providers, Agents);
        Sessions = new AutoSystem.AgentSessionFactory(Providers, Agents, Credentials, SessionAgents, Questions, new AutoSystem.AppTools(Launcher), SessionStates, Context);
        Network = new AutoSystem.NetworkManager(Runner);
        Power = new AutoSystem.PowerController(Runner);
        Orchestrator = new AutoSystem.SetupOrchestrator(new AutoSystem.SetupInstructions(Paths), new AutoSystem.SetupStateStore(Paths), Runner, new AutoSystem.ProgressEstimator(clock));
        Provisioner = new AutoSystem.BrowserProvisioner(new AutoSystem.BrowserInstaller(Runner, new AutoSystem.BrowserInstallOptions()), Network, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));
        SignIn = new AutoSystem.SignInService(Provisioner, new AutoSystem.BrowserLauncher(Launcher), Compositor, StartReceiver);
        Setups = new AutoSystem.IAgentSetup.Factory(Providers, Agents, Credentials, Provisioner, SignIn, clock);
        FirstRun = new AutoSystem.FirstRun(Network, Providers, Agents, Credentials, new AutoSystem.SetupStateStore(Paths), Orchestrator, Sessions, Power, Provisioner, new AutoSystem.LockPassword(Paths.LockFile), new AutoSystem.AgentReadyCheck(), Setups.Create(), SessionNames, SessionStates);
    }

    /// <inheritdoc />
    public AutoSystem.AutoSystemPaths Paths { get; }

    /// <inheritdoc />
    public AutoSystem.IProcessRunner Runner { get; }

    /// <inheritdoc />
    public AutoSystem.IAppLauncher Launcher { get; }

    /// <inheritdoc />
    public AutoSystem.IQuestionQueue Questions { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentProviders Providers { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentCredentials Credentials { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentModels Models { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentStore Agents { get; }

    /// <inheritdoc />
    public AutoSystem.ISessionAgents SessionAgents { get; }

    /// <inheritdoc />
    public AutoSystem.ISessionStates SessionStates { get; }

    /// <inheritdoc />
    public AutoSystem.ISessionNames SessionNames { get; }

    /// <inheritdoc />
    public AutoSystem.IContextFolder Context { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentSessionFactory Sessions { get; }

    /// <inheritdoc />
    public AutoSystem.INetworkManager Network { get; }

    /// <inheritdoc />
    public AutoSystem.IPowerController Power { get; }

    /// <inheritdoc />
    public AutoSystem.ISetupOrchestrator Orchestrator { get; }

    /// <inheritdoc />
    public AutoSystem.IBrowserProvisioner Provisioner { get; }

    /// <inheritdoc />
    public AutoSystem.ISignInService SignIn { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentSetup.IFactory Setups { get; }

    /// <inheritdoc />
    public AutoSystem.IFirstRun FirstRun { get; }

    /// <inheritdoc />
    public AutoSystem.ICompositorClient Compositor { get; }

    private AutoSystem.AppLaunchOptions LaunchOptions(string? appsUser)
    {
        string? runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        string? wayland = Environment.GetEnvironmentVariable("AUTOSYS_WAYLAND_DISPLAY") ?? Environment.GetEnvironmentVariable("WAYLAND_DISPLAY");
        return new AutoSystem.AppLaunchOptions
        {
            AppsUser = appsUser,
            WaylandDisplay = wayland is not null && runtime is not null && !Path.IsPathRooted(wayland) ? Path.Combine(runtime, wayland) : wayland,
            XDisplay = Environment.GetEnvironmentVariable("DISPLAY"),
            RuntimeDirectory = Environment.GetEnvironmentVariable("AUTOSYS_APPS_RUNTIME") ?? (appsUser is null ? null : AutoSystem.UnixUsers.RuntimeDirectory(appsUser)),
        };
    }

    private AutoSystem.ISignInCodeReceiver? StartReceiver()
    {
        try
        {
            return AutoSystem.SignInCodeReceiver.Start();
        }
        catch (HttpListenerException)
        {
            return null;
        }
    }
}
