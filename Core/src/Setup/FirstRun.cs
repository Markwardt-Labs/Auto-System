namespace Markwardt.AutoSystem;

/// <summary>The state machine behind the first-run wizard and install screen.</summary>
public interface IFirstRun
{
    /// <summary>Raised whenever the step, log, progress or error changed.</summary>
    event Action? Changed;

    /// <summary>Gets the current page.</summary>
    FirstRunStep Step { get; }

    /// <summary>Gets the last error to show, or null.</summary>
    string? Error { get; }

    /// <summary>Gets a value indicating whether work is running in the background.</summary>
    bool Busy { get; }

    /// <summary>Gets the flow that sets up the provider and creates the first agent, which is shown while <see cref="Step" /> is <see cref="FirstRunStep.Agent" />.</summary>
    IAgentSetup Agent { get; }

    /// <summary>Gets the log of the setup, newest last.</summary>
    IReadOnlyList<string> Log { get; }

    /// <summary>Gets the latest setup progress.</summary>
    SetupProgress? Progress { get; }

    /// <summary>Gets how far the setup is, from 0 to 100.</summary>
    int Percent { get; }

    /// <summary>Gets what the setup is doing right now, such as "Step 2 of 5: Hardware".</summary>
    string CurrentTask { get; }

    /// <summary>Forgets the error that is showing.</summary>
    void ClearError();

    /// <summary>Works out where to begin, resuming an earlier run.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Start(CancellationToken cancellation = default);

    /// <summary>Continues from the network page once the machine is online.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task ConfirmNetwork(CancellationToken cancellation = default);

    /// <summary>Sets the password that unlocks the computer and moves on.</summary>
    /// <param name="password">The password.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task SetPassword(string password, CancellationToken cancellation = default);

    /// <summary>Moves on without a password.</summary>
    void SkipPassword();

    /// <summary>Runs, or runs again, the agent's setup.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task RunSetup(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class FirstRun(
    INetworkManager network,
    IAgentProviders providers,
    IAgentStore agents,
    IAgentCredentials credentials,
    ISetupStateStore stateStore,
    ISetupOrchestrator orchestrator,
    IAgentSessionFactory sessions,
    IPowerController power,
    IBrowserProvisioner provisioner,
    ILockPassword lockPassword,
    IAgentReadyCheck readyCheck,
    IAgentSetup agent,
    ISessionNames names,
    ISessionStates states) : IFirstRun
{
    private readonly List<string> log = [];
    private bool checkingAgent;
    private string setupActivity = string.Empty;

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public FirstRunStep Step { get; private set; } = FirstRunStep.Network;

    /// <inheritdoc />
    public string? Error { get; private set; }

    /// <inheritdoc />
    public bool Busy { get; private set; }

    /// <inheritdoc />
    public IAgentSetup Agent => agent;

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
    public SetupProgress? Progress { get; private set; }

    /// <inheritdoc />
    public int Percent => Step == FirstRunStep.Setup ? orchestrator.Percent : 0;

    /// <inheritdoc />
    public string CurrentTask
        => Step switch
        {
            FirstRunStep.Setup when checkingAgent => "Checking that the agent works",
            FirstRunStep.Setup when Progress is SetupProgress p => setupActivity.Length > 0 ? $"{p.Title}: {setupActivity}" : p.Title,
            FirstRunStep.Setup => "Starting",
            _ => string.Empty,
        };

    /// <inheritdoc />
    public async Task Start(CancellationToken cancellation = default)
    {
        provisioner.Start();
        agent.Changed += FollowAgentSetup;
        orchestrator.Progress += progress =>
        {
            Progress = progress;
            if (progress.Phase != SetupPhase.Working)
            {
                setupActivity = string.Empty;
            }
            else if (progress.Activity is not null)
            {
                setupActivity = progress.Activity;
            }

            string? line = progress.Phase switch
            {
                SetupPhase.Started => $"[{progress.Index}/{progress.Total}] {progress.Title}",
                SetupPhase.Succeeded => $"[{progress.Index}/{progress.Total}] done: {progress.Summary}",
                SetupPhase.Working => progress.Output ?? (progress.Activity is null ? null : $"    {progress.Activity}"),
                _ => $"[{progress.Index}/{progress.Total}] failed: {progress.Summary}",
            };
            if (line is not null)
            {
                Append(line);
            }
            else
            {
                Changed?.Invoke();
            }
        };

        SetupState state = await stateStore.Load(cancellation);
        if (state.Complete)
        {
            SetStep(FirstRunStep.Done);
            return;
        }

        AgentEntry? entry = await agents.GetDefault(cancellation);
        IAgentProvider? provider = providers.Find(entry?.ProviderId);
        if (provider is not null && await provider.IsInstalled(cancellation) && await credentials.IsSignedIn(provider, cancellation))
        {
            SetStep(FirstRunStep.Setup);
            return;
        }

        SetStep(FirstRunStep.Network);
    }

    /// <inheritdoc />
    public void ClearError()
    {
        Error = null;
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public async Task ConfirmNetwork(CancellationToken cancellation = default)
    {
        Error = null;
        if (await network.IsOnline(cancellation))
        {
            provisioner.CheckNow();
            SetStep(FirstRunStep.Password);
            return;
        }

        IReadOnlyList<NetworkDevice> devices = await network.Devices(cancellation);
        Error = devices.Any(d => d.Type is "ethernet" or "wifi" && d.State != "unavailable")
            ? "The computer is not online yet. Connect to a network and try again."
            : "No usable network device was found. Some Wi-Fi cards need firmware that is not part of this free image: plug in an Ethernet cable or tether a phone over USB, then try again.";
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public async Task SetPassword(string password, CancellationToken cancellation = default)
    {
        Error = null;
        if (password.Length == 0)
        {
            Error = "Type a password, or skip this step.";
            Changed?.Invoke();
            return;
        }

        await Work(async () =>
        {
            await lockPassword.Set(password, cancellation);
            SetStep(FirstRunStep.Agent);
        });
    }

    /// <inheritdoc />
    public void SkipPassword()
    {
        Error = null;
        SetStep(FirstRunStep.Agent);
    }

    /// <inheritdoc />
    public async Task RunSetup(CancellationToken cancellation = default)
    {
        // Claimed before anything is awaited or announced, so that a second call, also one made by a listener, does nothing.
        lock (log)
        {
            if (Busy)
            {
                return;
            }

            Busy = true;
            log.Clear();
        }

        SetStep(FirstRunStep.Setup);
        await Work(async () =>
        {
            SetupState state = await stateStore.Load(cancellation);
            IPromptSession session = state.SessionId is not null && !state.Complete
                ? await TryLoad(state.SessionId, cancellation) ?? await sessions.Create(null, cancellation)
                : await sessions.Create(null, cancellation);
            await using (session)
            using (session.Output.Subscribe(new PromptObserver<PromptEvent>(promptEvent =>
            {
                if (PromptEventText.Summarize(promptEvent) is string line)
                {
                    Append(line);
                }
            })))
            {
                // Setting the computer up is large work.
                await sessions.Escalate(session, cancellation);
                state = await stateStore.Load(cancellation);
                if (state.CompletedSteps.Count == 0)
                {
                    checkingAgent = true;
                    Append("Checking that the agent can run commands.");
                    ReadyResult ready = await readyCheck.Run(session, cancellation);
                    checkingAgent = false;
                    Append(ready.Ready ? $"The agent is ready: {ready.Summary}" : $"The agent is not ready: {ready.Summary}");
                    if (!ready.Ready)
                    {
                        Error = $"The agent could not run a test command: {ready.Summary}";
                        return;
                    }
                }

                SetupOutcome outcome = await orchestrator.Run(session, cancellation);
                switch (outcome)
                {
                    case SetupOutcome.Completed:
                        await names.Set(session.Id, "Computer setup", cancellation);
                        await states.Complete(session.Id, cancellation);
                        SetStep(FirstRunStep.Done);
                        break;
                    case SetupOutcome.RebootRequired:
                        Append("Restarting to continue the setup.");
                        await power.Reboot(cancellation);
                        break;
                    default:
                        Error = (await stateStore.Load(cancellation)).FailureSummary ?? "A setup step failed.";
                        break;
                }
            }
        });
    }

    private void FollowAgentSetup()
    {
        if (Step == FirstRunStep.Agent && agent.Step == AgentSetupStep.Done)
        {
            SetStep(FirstRunStep.Setup);
            return;
        }

        Changed?.Invoke();
    }

    private async Task<IPromptSession?> TryLoad(string id, CancellationToken cancellation)
    {
        try
        {
            return await sessions.Load(id, cancellation);
        }
        catch (PromptSessionException)
        {
            return null;
        }
    }

    private async Task Tick(CancellationToken cancellation)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellation))
            {
                if (Step == FirstRunStep.Setup)
                {
                    Changed?.Invoke();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task Work(Func<Task> work)
    {
        Busy = true;
        Error = null;
        Changed?.Invoke();
        using CancellationTokenSource ticking = new();
        _ = Tick(ticking.Token);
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

    private void SetStep(FirstRunStep step)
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
