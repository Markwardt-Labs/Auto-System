namespace Markwardt.AutoSystem.Service;

/// <summary>The entry point of <c>auto-agent</c>: the service that runs the agent sessions of the machine, and the commands that work with it.</summary>
internal sealed class ServiceProgram
{
    private static Task<int> Main(string[] args)
        => new ServiceProgram().Run(args);

    private string Socket => Environment.GetEnvironmentVariable(AgentProtocol.SocketVariable) is { Length: > 0 } named ? named : AgentProtocol.DefaultSocket;

    private async Task<int> Run(string[] args)
    {
        if (args is ["serve"])
        {
            return await Serve();
        }

        using CancellationTokenSource interrupted = new();
        Console.CancelKeyPress += (_, pressed) =>
        {
            pressed.Cancel = true;
            interrupted.Cancel();
        };
        await using RemoteAgentService service = new(Socket, patience: TimeSpan.FromSeconds(3));
        AutoSystemPaths paths = AutoSystemPaths.FromEnvironment();
        ProcessRunner runner = new();
        await using AgentStack stack = new(paths, runner, new AppLauncher(runner, () => AppLaunchOptions.FromEnvironment(Environment.GetEnvironmentVariable)), service, TimeProvider.System);
        BenchRunner bench = new(service, new TurnWaiter(service), runner);
        AgentAdder adder = new(stack.Providers, stack.Credentials, stack.Agents);
        return await new AgentCommandLine(service, service, Console.Out, Console.Error, stack.Standing, bench, adder).Run(args, interrupted.Token);
    }

    private async Task<int> Serve()
    {
        AutoSystemPaths paths = AutoSystemPaths.FromEnvironment();
        ProcessRunner runner = new();
        QuestionQueue questions = new(paths.Questions);
        AppLauncher launcher = new(runner, () => AppLaunchOptions.FromEnvironment(Environment.GetEnvironmentVariable));
        await using AgentStack stack = new(paths, runner, launcher, questions, TimeProvider.System);
        string published = Path.Combine(paths.RuntimeDirectory, "desktop.env");
        DesktopEnvironment desktop = new(published);
        TurnStore turns = new(paths);
        AgentService service = new(stack.Sessions, stack.SessionNames, stack.SessionStates, stack.Agents, questions, turns, desktop, stack.Snapshots);
        await using AgentServer server = new(service, questions, Socket);
        server.Unattended += (title, body) => _ = Task.Run(() => Notify(paths, desktop, title, body));
        ServiceHealth health = new(Environment.GetEnvironmentVariable("AUTOSYS_AGENT_STATE") ?? Path.Combine(paths.DataDirectory, "agent-service"), Environment.ProcessPath, TimeSpan.FromSeconds(30));

        using CancellationTokenSource stop = new();
        Action<PosixSignalContext> ask = signal =>
        {
            signal.Cancel = true;
            stop.Cancel();
        };
        using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ask);
        using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, ask);

        server.Listen();
        Console.WriteLine($"auto-agent listening on {Socket}");
        Task confirmed = health.Confirm(stop.Token);
        try
        {
            // Work that a restart of the computer cut off starts when the desktop is up, so that the agent sees the screen.
            if ((await turns.All(stop.Token)).Count > 0)
            {
                await WaitFor(published, TimeSpan.FromSeconds(30), stop.Token);
            }

            await service.Start(stop.Token);
            StandingRunner standing = new(stack.Standing, service, new SystemWatch(runner), TimeProvider.System);
            using PeriodicTimer timer = new(TimeSpan.FromSeconds(20));
            do
            {
                try
                {
                    await standing.Tick(stop.Token);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or AgentServiceException)
                {
                    Console.Error.WriteLine("The standing requests could not be looked at: " + exception.Message);
                }
            }
            while (await timer.WaitForNextTickAsync(stop.Token));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            // The service ends first, so that what stops because of this is not taken for finished work.
            await service.DisposeAsync();
        }

        health.Clear();
        try
        {
            await confirmed;
        }
        catch (OperationCanceledException)
        {
        }

        return 0;
    }

    private async Task WaitFor(string file, TimeSpan longest, CancellationToken cancellation = default)
    {
        for (int waited = 0; !File.Exists(file) && waited < longest.TotalSeconds; waited++)
        {
            await Task.Delay(1000, cancellation);
        }
    }

    private async Task Notify(AutoSystemPaths paths, IDesktopEnvironment desktop, string title, string body, CancellationToken cancellation = default)
    {
        try
        {
            await desktop.Apply(cancellation);
            await using CompositorClient compositor = new();
            await compositor.Connect(Environment.GetEnvironmentVariable("AUTOSYS_IPC_SOCKET") ?? paths.CompositorSocket, cancellation);
            await compositor.Notify(title, body.Length > 300 ? body[..300] + "..." : body, 15000, cancellation);
        }
        catch (Exception exception) when (exception is IOException or SocketException or CompositorException or InvalidOperationException)
        {
            // Without a desktop there is nobody to notify; the question or the reply waits.
        }
    }
}
