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
    /// Gets the agent sessions and questions: those of the agent service when the machine runs one, otherwise sessions this runtime runs itself.
    /// </summary>
    AutoSystem.IAgentService AgentService { get; }

    /// <summary>
    /// Gets the requests the agent is asked again by itself.
    /// </summary>
    AutoSystem.IStandingRequests Standing { get; }

    /// <summary>
    /// Gets the saved states of the system.
    /// </summary>
    AutoSystem.ISnapshots Snapshots { get; }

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
    /// Gets the optional password that unlocks the computer.
    /// </summary>
    AutoSystem.ILockPassword LockPassword { get; }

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
        Launcher = new AutoSystem.AppLauncher(Runner, () => AutoSystem.AppLaunchOptions.FromEnvironment(Environment.GetEnvironmentVariable));
        TimeProvider clock = TimeProvider.System;
        AutoSystem.RemoteAgentService? remote = AutoSystem.AgentProtocol.FindSocket(Environment.GetEnvironmentVariable) is string socket ? new(socket, isInterface: true) : null;
        AutoSystem.QuestionQueue questions = new();
        AutoSystem.AgentStack stack = new(Paths, Runner, Launcher, (AutoSystem.IQuestionAsker?)remote ?? questions, clock);
        Providers = stack.Providers;
        Credentials = stack.Credentials;
        Models = new AutoSystem.AgentModels(Credentials);
        Agents = stack.Agents;
        AgentService = (AutoSystem.IAgentService?)remote ?? new AutoSystem.AgentService(stack.Sessions, stack.SessionNames, stack.SessionStates, stack.Agents, questions);
        Standing = stack.Standing;
        Snapshots = stack.Snapshots;
        Network = new AutoSystem.NetworkManager(Runner);
        Power = new AutoSystem.PowerController(Runner);
        Orchestrator = new AutoSystem.SetupOrchestrator(new AutoSystem.SetupInstructions(Paths), new AutoSystem.SetupStateStore(Paths), Runner, new AutoSystem.ProgressEstimator(clock));
        Provisioner = new AutoSystem.BrowserProvisioner(new AutoSystem.BrowserInstaller(Runner, new AutoSystem.BrowserInstallOptions()), Network, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));
        SignIn = new AutoSystem.SignInService(Provisioner, new AutoSystem.BrowserLauncher(Launcher), Compositor, StartReceiver);
        Setups = new AutoSystem.IAgentSetup.Factory(Providers, Agents, Credentials, Provisioner, SignIn, clock);
        LockPassword = new AutoSystem.LockPassword(Paths.LockFile);
        FirstRun = new AutoSystem.FirstRun(Network, Providers, Agents, Credentials, new AutoSystem.SetupStateStore(Paths), Orchestrator, stack.Sessions, Power, Provisioner, LockPassword, new AutoSystem.AgentReadyCheck(), Setups.Create(), stack.SessionNames, stack.SessionStates);
    }

    /// <inheritdoc />
    public AutoSystem.AutoSystemPaths Paths { get; }

    /// <inheritdoc />
    public AutoSystem.IStandingRequests Standing { get; }

    /// <inheritdoc />
    public AutoSystem.ISnapshots Snapshots { get; }

    /// <inheritdoc />
    public AutoSystem.IProcessRunner Runner { get; }

    /// <inheritdoc />
    public AutoSystem.IAppLauncher Launcher { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentProviders Providers { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentCredentials Credentials { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentModels Models { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentStore Agents { get; }

    /// <inheritdoc />
    public AutoSystem.IAgentService AgentService { get; }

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
    public AutoSystem.ILockPassword LockPassword { get; }

    /// <inheritdoc />
    public AutoSystem.ICompositorClient Compositor { get; }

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
