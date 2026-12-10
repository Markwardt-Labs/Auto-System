namespace Markwardt.AutoSystem;

/// <summary>Codex from OpenAI.</summary>
public sealed class CodexProvider(IProcessRunner runner) : IAgentProvider
{
    internal static AgentAuthStatus ParseStatus(ProcessResult result)
    {
        string text = $"{result.Output}\n{result.Error}";
        if (!result.Succeeded || !text.Contains("Logged in", StringComparison.Ordinal) || text.Contains("Not logged in", StringComparison.OrdinalIgnoreCase))
        {
            return new AgentAuthStatus(false, null, null);
        }

        return new AgentAuthStatus(true, text.Contains("API key", StringComparison.OrdinalIgnoreCase) ? "API key" : "ChatGPT", null);
    }

    internal static string? ResolveCommand()
        => AgentCommands.Find("codex", Path.Combine(AgentCommands.Home, ".local", "bin"));

    /// <inheritdoc />
    public string Id => "codex";

    /// <inheritdoc />
    public string DisplayName => "Codex";

    /// <inheritdoc />
    public string Vendor => "OpenAI";

    /// <inheritdoc />
    public string TermsUrl => "https://openai.com/policies/terms-of-use/";

    /// <inheritdoc />
    public string Badge => "X";

    /// <inheritdoc />
    public string Detail => "Sign in with a ChatGPT plan or use an OpenAI API key.";

    /// <inheritdoc />
    public string ApiKeyHint => "sk-...";

    /// <inheritdoc />
    public bool RequiresSignIn => true;

    /// <inheritdoc />
    public string? SignInCommand => "codex login";

    /// <inheritdoc />
    public string? DefaultModel => null;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> PreferredSettings { get; } = new Dictionary<string, string>();

    /// <inheritdoc />
    public IReadOnlyList<PromptModel> DownloadableModels { get; } = [];

    /// <inheritdoc />
    public string? GlobalInstructionsFile => Path.Combine(AgentCommands.Home, ".codex", "AGENTS.md");

    private string InstallScript
        => $$"""
            set -euo pipefail
            {{AgentCommands.DownloadFunction}}
            case "$(uname -m)" in
              x86_64) target=x86_64-unknown-linux-musl ;;
              aarch64|arm64) target=aarch64-unknown-linux-musl ;;
              *) echo "This computer's processor is not supported."; exit 1 ;;
            esac
            dest="$HOME/.local/bin"
            mkdir -p "$dest"
            tmp=$(mktemp -d)
            trap 'rm -rf "$tmp"' EXIT
            echo "@progress 2 Downloading Codex"
            download "https://github.com/openai/codex/releases/latest/download/codex-$target.tar.gz" "$tmp/codex.tar.gz" 2 90 "Downloading Codex"
            echo "@progress 92 Unpacking Codex"
            tar -xzf "$tmp/codex.tar.gz" -C "$tmp"
            install -m 755 "$tmp/codex-$target" "$dest/codex"
            echo "@progress 98 Checking Codex"
            "$dest/codex" --version
            """;

    /// <inheritdoc />
    public int EstimateInstallSeconds()
        => 60;

    /// <inheritdoc />
    public Task<bool> IsInstalled(CancellationToken cancellation = default)
        => Task.FromResult(ResolveCommand() is not null);

    /// <inheritdoc />
    public async Task<bool> Install(Action<string> onLine, CancellationToken cancellation = default)
    {
        ProcessResult result = await runner.Run("bash", ["-c", InstallScript], new ProcessOptions { OnLine = onLine }, cancellation);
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

        return ParseStatus(await runner.Run(command, ["login", "status"], null, cancellation));
    }

    /// <inheritdoc />
    public IAgentLogin BeginLogin()
        => new PtyAgentLogin(ResolveCommand() ?? "codex", ["login"]);

    /// <inheritdoc />
    public IAgentLogin BeginConsoleLogin()
        => new PtyAgentLogin(ResolveCommand() ?? "codex", ["login", "--device-auth"]);

    /// <inheritdoc />
    public IPromptProvider CreateProvider()
        => new PromptProvider(new CodexEngine(ResolveCommand() ?? "codex"));

    /// <inheritdoc />
    public IPromptProvider CreateIsolatedProvider(string dataFolder)
        => new PromptProvider(new CodexEngine(ResolveCommand() ?? "codex"), dataFolder);
}
