namespace Markwardt.AutoSystem;

/// <inheritdoc />
internal sealed class AgentSetup(IAgentProviders providers, IAgentStore agents, IAgentCredentials credentials, IBrowserProvisioner provisioner, ISignInService signIn, IProgressEstimator installProgress) : IAgentSetup
{
    private readonly List<string> log = [];
    private PreparationItem[] preparation = [];
    private int forwarded;
    private int agentLines;
    private bool installReported;
    private string installTask = string.Empty;
    private int modelPercent;
    private string modelTask = string.Empty;

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public AgentSetupStep Step { get; private set; } = AgentSetupStep.ChooseProvider;

    /// <inheritdoc />
    public string? Error { get; private set; }

    /// <inheritdoc />
    public bool Busy { get; private set; }

    /// <inheritdoc />
    public IAgentProvider? Provider { get; private set; }

    /// <inheritdoc />
    public ISignInSession? Login { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<string> Log
    {
        get
        {
            lock (log)
            {
                return [.. log];
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PreparationItem> Preparation => preparation;

    /// <inheritdoc />
    public string SignInStatus => Login?.Status ?? string.Empty;

    /// <inheritdoc />
    public int Percent
        => Step switch
        {
            AgentSetupStep.Install => installProgress.Percent,
            AgentSetupStep.ChooseModel => modelPercent,
            _ => 0,
        };

    /// <inheritdoc />
    public string CurrentTask
        => Step switch
        {
            AgentSetupStep.Install => installTask,
            AgentSetupStep.ChooseModel => modelTask,
            _ => string.Empty,
        };

    /// <inheritdoc />
    public AgentEntry? Editing { get; private set; }

    /// <inheritdoc />
    public AgentEntry? Created { get; private set; }

    /// <inheritdoc />
    public async Task Reset(CancellationToken cancellation = default)
    {
        await DisposeLogin();
        Provider = null;
        Editing = null;
        Created = null;
        Error = null;
        preparation = [];
        lock (log)
        {
            log.Clear();
        }

        SetStep(AgentSetupStep.ChooseProvider);
    }

    /// <inheritdoc />
    public async Task Edit(AgentEntry agent, CancellationToken cancellation = default)
    {
        await Reset(cancellation);
        Editing = agent;
        Provider = providers.Find(agent.ProviderId);
        Error = Provider is null ? $"The provider of {agent.Name} is not available." : null;
        SetStep(AgentSetupStep.ChooseModel);
    }

    /// <inheritdoc />
    public async Task ChooseProvider(string providerId, CancellationToken cancellation = default)
    {
        await DisposeLogin();
        Provider = providers.Find(providerId) ?? throw new ArgumentException($"Unknown provider {providerId}.", nameof(providerId));
        forwarded = 0;
        agentLines = 0;
        installReported = false;
        installProgress.Reset([90, Provider.EstimateInstallSeconds()]);
        installProgress.Begin(0);
        installTask = "Installing the web browser";
        SetPreparation(PreparationState.Pending, PreparationState.Pending, string.Empty, string.Empty);
        SetStep(AgentSetupStep.Install);
        await Work(
            async () =>
            {
                provisioner.Changed += ForwardBrowserProgress;
                try
                {
                    SetPreparation(PreparationState.Working, PreparationState.Pending, "Installing Firefox", string.Empty);
                    await provisioner.WhenReady(cancellation);
                    installProgress.Begin(1);
                    installTask = $"Installing {Provider.DisplayName}";
                    SetPreparation(PreparationState.Done, PreparationState.Working, "Ready", $"Installing {Provider.DisplayName}");
                    if (!await Provider.IsInstalled(cancellation) && !await Provider.Install(AppendInstallLine, cancellation))
                    {
                        SetPreparation(PreparationState.Done, PreparationState.Failed, "Ready", "Could not be installed");
                        Error = $"{Provider.DisplayName} could not be installed. Check the network connection and try again.";
                        return;
                    }

                    installProgress.Finish();
                    installTask = "Done";
                    SetPreparation(PreparationState.Done, PreparationState.Done, "Ready", "Ready");
                    SetStep(await credentials.IsSignedIn(Provider, cancellation) ? AgentSetupStep.ChooseModel : AgentSetupStep.SignIn);
                }
                finally
                {
                    provisioner.Changed -= ForwardBrowserProgress;
                }
            },
            AgentSetupStep.Install);
    }

    /// <inheritdoc />
    public async Task RetryInstall(CancellationToken cancellation = default)
    {
        if (Provider is not null)
        {
            await ChooseProvider(Provider.Id, cancellation);
        }
    }

    /// <inheritdoc />
    public async Task ChangeProvider(CancellationToken cancellation = default)
    {
        await DisposeLogin();
        Error = null;
        SetStep(AgentSetupStep.ChooseProvider);
    }

    /// <inheritdoc />
    public async Task BeginLogin(CancellationToken cancellation = default)
    {
        if (Provider is null)
        {
            return;
        }

        Error = null;
        if (Login is not null)
        {
            await Login.DisposeAsync();
        }

        IAgentProvider provider = Provider;
        ISignInSession session = signIn.Begin(provider);
        Login = session;
        session.Changed += () => Changed?.Invoke();
        Changed?.Invoke();
        _ = Task.Run(
            async () =>
            {
                bool finished = await session.Completion;
                if (Login != session)
                {
                    return;
                }

                AgentAuthStatus status = await provider.GetAuthStatus(CancellationToken.None);
                if (finished && status.LoggedIn)
                {
                    SetStep(AgentSetupStep.ChooseModel);
                }
                else
                {
                    Login = null;
                    await session.DisposeAsync();
                    Error = "Signing in did not finish. Try again, or use an API key instead.";
                    Changed?.Invoke();
                }
            },
            CancellationToken.None);
    }

    /// <inheritdoc />
    public async Task OpenBrowser(CancellationToken cancellation = default)
    {
        if (Login is not null)
        {
            await Login.OpenBrowser(cancellation);
        }
    }

    /// <inheritdoc />
    public async Task UseApiKey(string apiKey, CancellationToken cancellation = default)
    {
        if (Provider is null)
        {
            return;
        }

        IAgentProvider provider = Provider;
        await Work(
            async () =>
            {
                string? problem = await credentials.SaveApiKey(provider, apiKey, cancellation);
                if (problem is not null)
                {
                    Error = $"The key did not work: {problem}";
                    return;
                }

                SetStep(AgentSetupStep.ChooseModel);
            },
            AgentSetupStep.SignIn);
    }

    /// <inheritdoc />
    public void ClearError()
    {
        Error = null;
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public async Task Finish(string name, string? modelId, IReadOnlyDictionary<string, string> modelSettings, CancellationToken cancellation = default)
    {
        if (Provider is null)
        {
            return;
        }

        IAgentProvider provider = Provider;
        modelPercent = 0;
        modelTask = string.Empty;
        await Work(
            async () =>
            {
                if (modelId is not null && !await provider.HasModel(modelId, cancellation))
                {
                    modelTask = "Downloading the model";
                    Changed?.Invoke();
                    if (!await provider.PrepareModel(modelId, AppendModelLine, cancellation))
                    {
                        Error = "The model could not be downloaded. Check the network connection and try again.";
                        return;
                    }
                }

                AgentEntry entry = new() { Id = Editing?.Id ?? Guid.NewGuid().ToString("N"), Name = name, ProviderId = provider.Id, ModelId = modelId, Settings = modelSettings };
                await agents.Save(entry, cancellation);
                Created = entry;
                SetStep(AgentSetupStep.Done);
            },
            AgentSetupStep.ChooseModel);
    }

    private void ForwardBrowserProgress()
    {
        IReadOnlyList<string> lines = provisioner.Log;
        for (; forwarded < lines.Count; forwarded++)
        {
            Append(lines[forwarded]);
            installProgress.Report(BrowserMilestone(lines[forwarded]) / 50.0);
        }

        if (preparation.Length == 2 && preparation[0].State == PreparationState.Working)
        {
            string detail = provisioner.Error ?? "Installing Firefox";
            SetPreparation(provisioner.Error is null ? PreparationState.Working : PreparationState.Failed, preparation[1].State, detail, preparation[1].Detail);
        }

        Changed?.Invoke();
    }

    private void AppendInstallLine(string raw)
    {
        string line = PtyAgentLogin.StripEscapes(raw);
        string? activity = SetupOrchestrator.ParseProgressLine(line, out double fraction);
        if (activity is not null)
        {
            installReported = true;
            installProgress.Report(fraction);
            if (activity.Length > 0)
            {
                installTask = activity;
            }

            Changed?.Invoke();
            return;
        }

        if (!installReported)
        {
            installProgress.Report(Math.Min(0.95, ++agentLines * 0.02));
        }

        Append(line);
    }

    private void AppendModelLine(string raw)
    {
        string line = PtyAgentLogin.StripEscapes(raw);
        string? activity = SetupOrchestrator.ParseProgressLine(line, out double fraction);
        if (activity is null)
        {
            Append(line);
            return;
        }

        modelPercent = (int)Math.Round(fraction * 100);
        if (activity.Length > 0)
        {
            modelTask = activity;
        }

        Changed?.Invoke();
    }

    private int BrowserMilestone(string line)
        => line switch
        {
            _ when line.StartsWith("Finishing", StringComparison.Ordinal) => 5,
            _ when line.StartsWith("Updating", StringComparison.Ordinal) => 10,
            _ when line.StartsWith("Installing", StringComparison.Ordinal) => 20,
            _ when line.StartsWith("The browser is ready", StringComparison.Ordinal) => 45,
            _ => 0,
        };

    private void SetPreparation(PreparationState browserState, PreparationState agentState, string browserDetail, string agentDetail)
    {
        preparation =
        [
            new PreparationItem("Web browser", browserState, browserDetail),
            new PreparationItem(Provider?.DisplayName ?? "Agent", agentState, agentDetail),
        ];
        Changed?.Invoke();
    }

    private async Task DisposeLogin()
    {
        if (Login is not null)
        {
            ISignInSession session = Login;
            Login = null;
            await session.DisposeAsync();
        }
    }

    private async Task Tick(AgentSetupStep step, CancellationToken cancellation)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellation))
            {
                if (Step == step)
                {
                    Changed?.Invoke();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task Work(Func<Task> work, AgentSetupStep step)
    {
        Busy = true;
        Error = null;
        Changed?.Invoke();
        using CancellationTokenSource ticking = new();
        _ = Tick(step, ticking.Token);
        try
        {
            await work();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Error = exception.Message;
        }
        finally
        {
            await ticking.CancelAsync();
            Busy = false;
            Changed?.Invoke();
        }
    }

    private void SetStep(AgentSetupStep step)
    {
        Step = step;
        Changed?.Invoke();
    }

    private void Append(string line)
    {
        lock (log)
        {
            log.Add(line);
            if (log.Count > 500)
            {
                log.RemoveAt(0);
            }
        }

        Changed?.Invoke();
    }
}
