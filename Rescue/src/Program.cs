namespace Markwardt.AutoSystem.Rescue;

/// <summary>The entry point of the rescue app: builds it and runs it as the arguments say.</summary>
internal sealed class RescueProgram
{
    private static Task<int> Main(string[] args)
        => new RescueProgram().Run(args);

    private string Usage => """
        Auto System Rescue: get help from an agent when the desktop is broken.
          auto-rescue            open it in this terminal
          auto-rescue --console  stay on a text console, waiting for Enter, behind the lock password
          auto-rescue watch      keep saving earlier versions of the shell scripts
        """;

    private async Task<int> Run(string[] args)
    {
        string? mode = args.Length == 1 ? args[0] : null;
        if (args.Length > 1 || mode is not (null or "--console" or "watch"))
        {
            Console.WriteLine(Usage);
            return args is ["--help" or "-h"] ? 0 : 2;
        }

        // The agents, their sign-ins and the history belong to the account the shell runs as.
        if (Environment.UserName == "root" && Directory.Exists("/home/agent"))
        {
            return await RunAsAgent(args);
        }

        RescuePaths paths = RescuePaths.From(Environment.GetEnvironmentVariable);
        IProcessRunner runner = new DetachedRunner(new ProcessRunner());
        ScriptTree tree = new();
        TimeProvider clock = TimeProvider.System;
        ScriptHistory history = new(paths, new HistoryLimits(), tree, clock);
        if (mode == "watch")
        {
            await new HistoryWatcher(paths, history, Console.Error.WriteLine, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(60)).Run();
            return 0;
        }

        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            Console.Error.WriteLine("auto-rescue needs a terminal.");
            return 2;
        }

        bool onConsole = mode == "--console";
        bool inWindow = !onConsole && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is not null;
        AutoSystemPaths shared = AutoSystemPaths.FromEnvironment() with { DataDirectory = paths.Data };
        string terminal = Path.GetFileName(new FileInfo("/proc/self/fd/0").LinkTarget ?? "");
        IRescueConsole console = new RescueConsole(new KeySource(), Console.Out, onConsole ? new ConsoleGuard(new LockPassword(shared.LockFile), terminal) : null);
        Console.TreatControlCAsInput = true;

        using HttpClient http = new() { Timeout = Timeout.InfiniteTimeSpan };
        IAgentProviders providers = new AgentProviders([new ClaudeProvider(runner), new CodexProvider(runner), new LocalProvider(runner, new Ollama(http), LocalModel.Recommend(new SystemMemory().TotalBytes))]);
        IAgentStore agents = new AgentStore(shared);
        IAgentCredentials credentials = new AgentCredentials(new AgentSettingsStore(shared));
        INetworkManager network = new NetworkManager(runner);
        ScriptReset reset = new(paths, tree, runner, Environment.UserName);
        RepairNotes notes = new(paths, clock);
        PageOpener opener = new(runner, Environment.GetEnvironmentVariable);
        RescueChat chat = new(console, providers, credentials, agents, paths);
        await using RemoteAgentService? chats = AgentProtocol.FindSocket(Environment.GetEnvironmentVariable) is string socket ? new(socket, isInterface: true, patience: TimeSpan.FromSeconds(2)) : null;
        RescueApp app = new(
            console,
            agents,
            providers,
            new BriefingBuilder(paths, shared, new BriefingSources(), runner, network, reset, history, notes, clock),
            new AgentWizard(console, providers, credentials, new AgentModels(credentials), agents, inWindow ? opener.Open : null),
            new NetworkMenu(console, network),
            network,
            chat,
            history,
            reset,
            notes,
            new Snapshots(runner),
            inWindow,
            chats);

        using FileStream? held = await Share(paths, chat);
        if (!onConsole)
        {
            await app.Run();
            return 0;
        }

        while (true)
        {
            console.Clear();
            console.WriteLine("Press Enter to open Auto System Rescue.");
            await console.WaitForEnter();
            await app.Run();
        }
    }

    // Conversations left by an app that was killed are deleted only when no other one is open.
    private async Task<FileStream?> Share(RescuePaths paths, IRescueChat chat)
    {
        string file = Path.Combine(Path.GetDirectoryName(paths.Notes)!, "lock");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            try
            {
                await using FileStream alone = new(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                await chat.Clean();
            }
            catch (IOException)
            {
            }

            return new FileStream(file, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(exception.Message);
            return null;
        }
    }

    private async Task<int> RunAsAgent(string[] args)
    {
        ProcessStartInfo info = new("sudo") { UseShellExecute = false };
        string[] forwarded = ["AUTOSYS_DATA", "AUTOSYS_APPS_USER", "WAYLAND_DISPLAY", "AUTOSYS_WAYLAND_DISPLAY", "XDG_RUNTIME_DIR", "TERM", AgentProtocol.SocketVariable];
        foreach (string argument in (string[])["-n", "-u", "agent", "-H", "env", .. forwarded.Where(name => Environment.GetEnvironmentVariable(name) is not null).Select(name => $"{name}={Environment.GetEnvironmentVariable(name)}"), Environment.ProcessPath!, .. args])
        {
            info.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(info)!;
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}
