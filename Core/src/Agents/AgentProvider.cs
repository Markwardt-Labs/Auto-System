namespace Markwardt.AutoSystem;

/// <summary>A provider an agent can run on: a command line tool with its models, and how to install it, sign in to it and talk to it.</summary>
public interface IAgentProvider
{
    /// <summary>Gets the stable identifier.</summary>
    string Id { get; }

    /// <summary>Gets the name shown to the user.</summary>
    string DisplayName { get; }

    /// <summary>Gets the vendor's name.</summary>
    string Vendor { get; }

    /// <summary>Gets the page with the vendor's terms.</summary>
    string TermsUrl { get; }

    /// <summary>Gets the letter shown in the provider's badge.</summary>
    string Badge { get; }

    /// <summary>Gets a line about what choosing the provider means (how it signs in, what it downloads).</summary>
    string Detail { get; }

    /// <summary>Gets what an API key of the provider looks like, shown in the empty key box.</summary>
    string ApiKeyHint { get; }

    /// <summary>Gets the command that signs the tool in with a subscription when run in a terminal, or null when there is no sign-in.</summary>
    string? SignInCommand { get; }

    /// <summary>Gets a value indicating whether the user has to sign in (with an account or an API key) before the provider works.</summary>
    bool RequiresSignIn { get; }

    /// <summary>Gets the identifier of the model an agent runs when it names none, used when the tool offers it; null to run the first model the tool offers. The models themselves are always asked of the tool.</summary>
    string? DefaultModel { get; }

    /// <summary>Gets the values that settings of a model start with instead of the defaults the tool names, by setting identifier; a value the model does not accept is ignored. A local provider prefers the context window its model server runs models with.</summary>
    IReadOnlyDictionary<string, string> PreferredSettings { get; }

    /// <summary>Gets the models that can be downloaded and are not necessarily there yet, which is the one case a tool cannot list its models: a local provider has none until one is downloaded. Empty for a provider whose models are served.</summary>
    IReadOnlyList<PromptModel> DownloadableModels { get; }

    /// <summary>Gets the file in which the provider's tool reads instructions that apply to every session, or null when it has none.</summary>
    string? GlobalInstructionsFile { get; }

    /// <summary>Estimates the seconds an install of the tool takes, which weights it in the percentage of the install page.</summary>
    int EstimateInstallSeconds();

    /// <summary>Tells whether the provider's command line tool is installed.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> IsInstalled(CancellationToken cancellation = default);

    /// <summary>Downloads and installs the provider's command line tool from the vendor.</summary>
    /// <param name="onLine">Receives the installer's output; a line <c>@progress 40 Text</c> says how far the install is and what it does.</param>
    /// <param name="cancellation">Cancels the install.</param>
    Task<bool> Install(Action<string> onLine, CancellationToken cancellation = default);

    /// <summary>Tells whether a model is there to run, which is always so for a provider whose models are served.</summary>
    /// <param name="modelId">The model.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> HasModel(string modelId, CancellationToken cancellation = default);

    /// <summary>Downloads a model that is not there yet; does nothing for a provider whose models are served.</summary>
    /// <param name="modelId">The model.</param>
    /// <param name="onLine">Receives the progress lines, as <see cref="Install" /> does.</param>
    /// <param name="cancellation">Cancels the download.</param>
    Task<bool> PrepareModel(string modelId, Action<string> onLine, CancellationToken cancellation = default);

    /// <summary>Reads whether the tool is signed in, at no cost.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<AgentAuthStatus> GetAuthStatus(CancellationToken cancellation = default);

    /// <summary>Starts a subscription sign-in.</summary>
    IAgentLogin BeginLogin();

    /// <summary>Starts a subscription sign-in that does not need a browser on this computer.</summary>
    IAgentLogin BeginConsoleLogin();

    /// <summary>Creates the Live-Ai provider that drives the tool.</summary>
    IPromptProvider CreateProvider();

    /// <summary>Creates a provider whose sessions are kept in a folder of their own, away from every other session, and which ignores the user's settings and instruction files where the tool allows it.</summary>
    /// <param name="dataFolder">The folder for the sessions.</param>
    IPromptProvider CreateIsolatedProvider(string dataFolder);
}
