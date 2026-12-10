namespace Markwardt.AutoSystem;

/// <summary>Claude Code from Anthropic.</summary>
/// <param name="runner">Runs the tool's commands.</param>
/// <param name="isolatedCommand">The program that runs Claude Code without the user's settings and instruction files; the plain tool when it does not exist.</param>
public sealed class ClaudeProvider(IProcessRunner runner, string isolatedCommand = "/usr/libexec/auto-system/rescue-claude") : IAgentProvider
{
    internal static AgentAuthStatus ParseStatus(string json)
    {
        try
        {
            JsonObject status = JsonNode.Parse(json)!.AsObject();
            return new AgentAuthStatus(
                status["loggedIn"]?.GetValue<bool>() ?? false,
                status["authMethod"]?.GetValue<string>(),
                status["subscriptionType"]?.GetValue<string>());
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or NullReferenceException)
        {
            return new AgentAuthStatus(false, null, null);
        }
    }

    internal static string? ResolveCommand()
        => AgentCommands.Find("claude", Path.Combine(AgentCommands.Home, ".local", "bin"));

    /// <inheritdoc />
    public string Id => "claude";

    /// <inheritdoc />
    public string DisplayName => "Claude";

    /// <inheritdoc />
    public string Vendor => "Anthropic";

    /// <inheritdoc />
    public string TermsUrl => "https://www.anthropic.com/legal/consumer-terms";

    /// <inheritdoc />
    public string Badge => "C";

    /// <inheritdoc />
    public string Detail => "Sign in with a Claude plan or use an Anthropic API key.";

    /// <inheritdoc />
    public string ApiKeyHint => "sk-ant-...";

    /// <inheritdoc />
    public bool RequiresSignIn => true;

    /// <inheritdoc />
    public string? SignInCommand => "claude auth login";

    /// <inheritdoc />
    public string? DefaultModel => "sonnet";

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> PreferredSettings { get; } = new Dictionary<string, string>();

    /// <inheritdoc />
    public IReadOnlyList<PromptModel> DownloadableModels { get; } = [];

    /// <inheritdoc />
    public string? GlobalInstructionsFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "CLAUDE.md");

    /// <inheritdoc />
    public int EstimateInstallSeconds()
        => 40;

    /// <inheritdoc />
    public Task<bool> IsInstalled(CancellationToken cancellation = default)
        => Task.FromResult(ResolveCommand() is not null);

    /// <inheritdoc />
    public async Task<bool> Install(Action<string> onLine, CancellationToken cancellation = default)
    {
        ProcessResult result = await runner.Run(
            "bash",
            ["-c", "set -o pipefail; curl -fsSL https://claude.ai/install.sh | bash"],
            new ProcessOptions { OnLine = onLine },
            cancellation);
        return result.Succeeded && ResolveCommand() is not null;
    }

    /// <inheritdoc />
    public Task<bool> HasModel(string modelId, CancellationToken cancellation = default)
        => Task.FromResult(true);

    /// <inheritdoc />
    public Task<bool> PrepareModel(string modelId, Action<string> onLine, CancellationToken cancellation = default)
        => Task.FromResult(true);

    /// <inheritdoc />
    public async Task<AgentAuthStatus> GetAuthStatus(CancellationToken cancellation = default)
    {
        string? command = ResolveCommand();
        if (command is null)
        {
            return new AgentAuthStatus(false, null, null);
        }

        ProcessResult result = await runner.Run(command, ["auth", "status", "--json"], null, cancellation);
        return ParseStatus(result.Output);
    }

    /// <inheritdoc />
    public IAgentLogin BeginLogin()
        => new PtyAgentLogin(ResolveCommand() ?? "claude", ["auth", "login", "--claudeai"]);

    /// <inheritdoc />
    public IAgentLogin BeginConsoleLogin()
        => BeginLogin();

    /// <inheritdoc />
    public IPromptProvider CreateProvider()
        => new PromptProvider(new ClaudeEngine(ResolveCommand() ?? "claude"));

    /// <inheritdoc />
    public IPromptProvider CreateIsolatedProvider(string dataFolder)
        => new PromptProvider(new ClaudeEngine(File.Exists(isolatedCommand) ? isolatedCommand : ResolveCommand() ?? "claude"), dataFolder);
}
