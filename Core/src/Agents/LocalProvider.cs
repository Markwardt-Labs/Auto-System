namespace Markwardt.AutoSystem;

/// <summary>Models that run on this computer: OpenCode as the agent's tool and Ollama as the model server, both downloaded from the internet, and a model downloaded through Ollama.</summary>
public sealed class LocalProvider(IProcessRunner runner, IOllama ollama, LocalModel recommended, TimeSpan? serverWait = null) : IAgentProvider
{
    internal static string ModelId(LocalModel model)
        => $"ollama/{model.Model}";

    private static string TagOf(string modelId)
        => modelId.StartsWith("ollama/", StringComparison.Ordinal) ? modelId["ollama/".Length..] : modelId;

    private static string Describe(LocalModel model, bool suitsComputer)
        => $"By {model.Maker}. Downloads about {model.DownloadGigabytes.ToString("0.#", CultureInfo.InvariantCulture)} GB and suits computers with {model.MemoryGigabytes} GB of memory or more.{(suitsComputer ? " Suits this computer." : string.Empty)}";

    internal static string? ResolveCommand()
        => AgentCommands.Find("opencode", Path.Combine(AgentCommands.Home, ".opencode", "bin"), Path.Combine(AgentCommands.Home, ".local", "bin"));

    /// <inheritdoc />
    public string Id => "local";

    /// <inheritdoc />
    public string DisplayName => "Local model";

    /// <inheritdoc />
    public string Vendor => "this computer";

    /// <inheritdoc />
    public string TermsUrl => "https://ollama.com/library";

    /// <inheritdoc />
    public string Badge => "L";

    /// <inheritdoc />
    public string Detail => $"Runs on this computer, with no account, and nothing leaves it. Gemma 4 by default ({recommended.Title} suits this computer); other models can be chosen. The model is downloaded.";

    /// <inheritdoc />
    public string ApiKeyHint => string.Empty;

    /// <inheritdoc />
    public string? SignInCommand => null;

    /// <inheritdoc />
    public bool RequiresSignIn => false;

    /// <inheritdoc />
    public string? DefaultModel => ModelId(recommended);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> PreferredSettings { get; } = new Dictionary<string, string> { ["context"] = LocalModel.ContextLimit.ToString(CultureInfo.InvariantCulture) };

    /// <inheritdoc />
    public IReadOnlyList<PromptModel> DownloadableModels { get; } = [.. LocalModel.All.Select(model => new PromptModel { Id = ModelId(model), Name = model.Title, Description = Describe(model, model == recommended) })];

    /// <inheritdoc />
    public string? GlobalInstructionsFile => Path.Combine(AgentCommands.Home, ".config", "opencode", "AGENTS.md");

    /// <inheritdoc />
    public int EstimateInstallSeconds()
        => 150;

    /// <inheritdoc />
    public async Task<bool> IsInstalled(CancellationToken cancellation = default)
    {
        if (ResolveCommand() is null || AgentCommands.Find("ollama", "/usr/local/bin", "/usr/bin") is null)
        {
            return false;
        }

        for (int attempt = 0; attempt < 10 && !await ollama.IsRunning(cancellation); attempt++)
        {
            await Task.Delay(serverWait ?? TimeSpan.FromSeconds(2), cancellation);
        }

        return await ollama.IsRunning(cancellation);
    }

    /// <inheritdoc />
    public async Task<bool> Install(Action<string> onLine, CancellationToken cancellation = default)
    {
        ProcessResult tools = await runner.Run("bash", ["-c", ToolsScript(LocalModel.ContextLimit)], new ProcessOptions { OnLine = onLine }, cancellation);
        if (!tools.Succeeded)
        {
            return false;
        }

        onLine("@progress 100 Done");
        return await IsInstalled(cancellation);
    }

    /// <inheritdoc />
    public async Task<bool> HasModel(string modelId, CancellationToken cancellation = default)
        => await ollama.HasModel(TagOf(modelId), cancellation);

    /// <inheritdoc />
    public async Task<bool> PrepareModel(string modelId, Action<string> onLine, CancellationToken cancellation = default)
    {
        string tag = TagOf(modelId);
        if (await ollama.HasModel(tag, cancellation))
        {
            return true;
        }

        onLine($"@progress 1 Downloading {tag}");
        int last = -1;
        try
        {
            await ollama.Pull(tag, fraction =>
            {
                int percent = 1 + (int)(fraction * 98);
                if (percent != last)
                {
                    last = percent;
                    onLine($"@progress {percent} Downloading {tag}");
                }
            }, cancellation);
        }
        catch (Exception exception) when (exception is InvalidOperationException or HttpRequestException)
        {
            onLine($"The model could not be downloaded: {exception.Message}");
            return false;
        }

        onLine("@progress 100 Done");
        return await ollama.HasModel(tag, cancellation);
    }

    /// <inheritdoc />
    public async Task<AgentAuthStatus> GetAuthStatus(CancellationToken cancellation = default)
        => new(await IsInstalled(cancellation), "local", null);

    /// <inheritdoc />
    public IAgentLogin BeginLogin()
        => throw new NotSupportedException("A local model needs no sign-in.");

    /// <inheritdoc />
    public IAgentLogin BeginConsoleLogin()
        => BeginLogin();

    /// <inheritdoc />
    public IPromptProvider CreateProvider()
        => new PromptProvider(new OpenCodeEngine(ResolveCommand() ?? "opencode"));

    /// <inheritdoc />
    public IPromptProvider CreateIsolatedProvider(string dataFolder)
        => new PromptProvider(new OpenCodeEngine(ResolveCommand() ?? "opencode"), dataFolder);

    private string ToolsScript(int contextLimit)
        => $$"""
            set -euo pipefail
            {{AgentCommands.DownloadFunction}}
            if ! command -v ollama >/dev/null 2>&1; then
              echo "@progress 2 Preparing to install the model server"
              sudo -n apt-get install -y --no-install-recommends zstd curl ca-certificates
              tmp=$(mktemp -d)
              trap 'rm -rf "$tmp"' EXIT
              case "$(uname -m)" in x86_64) arch=amd64 ;; aarch64|arm64) arch=arm64 ;; *) echo "This computer's processor is not supported."; exit 1 ;; esac
              download "https://ollama.com/download/ollama-linux-$arch.tar.zst" "$tmp/ollama.tar.zst" 3 40 "Downloading the model server"
              echo "@progress 41 Installing the model server"
              sudo -n tar --zstd -xf "$tmp/ollama.tar.zst" -C /usr/local
              id ollama >/dev/null 2>&1 || sudo -n useradd -r -s /bin/false -U -m -d /usr/share/ollama ollama
              sudo -n usermod -a -G render,video ollama || true
              sudo -n tee /etc/systemd/system/ollama.service >/dev/null <<'UNIT'
            [Unit]
            Description=Ollama model server
            After=network-online.target

            [Service]
            ExecStart=/usr/local/bin/ollama serve
            User=ollama
            Group=ollama
            Restart=always
            RestartSec=3

            [Install]
            WantedBy=multi-user.target
            UNIT
            fi
            sudo -n mkdir -p /etc/systemd/system/ollama.service.d
            printf '[Service]\nEnvironment="OLLAMA_CONTEXT_LENGTH={{contextLimit}}"\nEnvironment="OLLAMA_KEEP_ALIVE=30m"\nEnvironment="OLLAMA_HOST=127.0.0.1:11434"\n' | sudo -n tee /etc/systemd/system/ollama.service.d/auto-system.conf >/dev/null
            sudo -n systemctl daemon-reload
            sudo -n systemctl enable ollama >/dev/null 2>&1
            sudo -n systemctl restart ollama
            echo "@progress 45 Starting the model server"
            for _ in $(seq 1 30); do
              curl -fsS http://127.0.0.1:11434/api/version >/dev/null 2>&1 && break
              sleep 1
            done
            curl -fsS http://127.0.0.1:11434/api/version >/dev/null
            if [ ! -x "$HOME/.opencode/bin/opencode" ] && ! command -v opencode >/dev/null 2>&1; then
              echo "@progress 47 Installing the agent tool"
              curl -fsSL https://opencode.ai/v2/install | bash -s -- --no-modify-path
            fi
            echo "@progress 54 The tools are ready"
            """;
}
