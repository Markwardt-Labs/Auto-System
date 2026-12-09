namespace Markwardt.AutoSystem;

/// <summary>The flow that creates an agent: choose a provider, install its tool, sign in, then name the agent and choose its model and settings. The first run and the Configuration tab both use it.</summary>
public interface IAgentSetup
{
    /// <summary>Raised when anything the pages show changed.</summary>
    event Action? Changed;

    /// <summary>Gets the current page.</summary>
    AgentSetupStep Step { get; }

    /// <summary>Gets the last error to show, or null.</summary>
    string? Error { get; }

    /// <summary>Gets a value indicating whether work is running in the background.</summary>
    bool Busy { get; }

    /// <summary>Gets the chosen provider.</summary>
    IAgentProvider? Provider { get; }

    /// <summary>Gets the sign-in in progress, if any.</summary>
    ISignInSession? Login { get; }

    /// <summary>Gets the log of the install, newest last.</summary>
    IReadOnlyList<string> Log { get; }

    /// <summary>Gets the rows of the install checklist.</summary>
    IReadOnlyList<PreparationItem> Preparation { get; }

    /// <summary>Gets a line about the sign-in in progress.</summary>
    string SignInStatus { get; }

    /// <summary>Gets how far the running work is, from 0 to 100.</summary>
    int Percent { get; }

    /// <summary>Gets what the running work is doing right now.</summary>
    string CurrentTask { get; }

    /// <summary>Gets the agent that is being edited, or null when a new agent is created.</summary>
    AgentEntry? Editing { get; }

    /// <summary>Gets the agent that was created or saved once the step is <see cref="AgentSetupStep.Done" />.</summary>
    AgentEntry? Created { get; }

    /// <summary>Goes back to the choice of providers and forgets what was chosen.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Reset(CancellationToken cancellation = default);

    /// <summary>Starts at the page for the name, model and settings with an existing agent, whose provider cannot be changed.</summary>
    /// <param name="agent">The agent.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Edit(AgentEntry agent, CancellationToken cancellation = default);

    /// <summary>Chooses a provider and installs its tool.</summary>
    /// <param name="providerId">The provider's identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task ChooseProvider(string providerId, CancellationToken cancellation = default);

    /// <summary>Installs the chosen provider again after a failure.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task RetryInstall(CancellationToken cancellation = default);

    /// <summary>Goes back to the choice of providers.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task ChangeProvider(CancellationToken cancellation = default);

    /// <summary>Starts, or restarts, the subscription sign-in.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task BeginLogin(CancellationToken cancellation = default);

    /// <summary>Shows the sign-in window again.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task OpenBrowser(CancellationToken cancellation = default);

    /// <summary>Tries an API key and signs in with it when it works.</summary>
    /// <param name="apiKey">The key.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task UseApiKey(string apiKey, CancellationToken cancellation = default);

    /// <summary>Clears the error.</summary>
    void ClearError();

    /// <summary>Creates the agent, or saves the one that is edited, after downloading its model when that is not there yet.</summary>
    /// <param name="name">The name of the agent.</param>
    /// <param name="modelId">The model, or null for the provider's default model.</param>
    /// <param name="modelSettings">The values of the model's settings.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Finish(string name, string? modelId, IReadOnlyDictionary<string, string> modelSettings, CancellationToken cancellation = default);

    /// <summary>Makes flows.</summary>
    public interface IFactory
    {
        /// <summary>Makes a new flow that starts at the choice of providers.</summary>
        IAgentSetup Create();
    }

    /// <inheritdoc />
    public sealed class Factory(IAgentProviders providers, IAgentStore agents, IAgentCredentials credentials, IBrowserProvisioner provisioner, ISignInService signIn, TimeProvider clock) : IFactory
    {
        /// <inheritdoc />
        public IAgentSetup Create()
            => new AgentSetup(providers, agents, credentials, provisioner, signIn, new ProgressEstimator(clock));
    }
}
