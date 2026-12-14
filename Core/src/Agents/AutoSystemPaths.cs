namespace Markwardt.AutoSystem;

/// <summary>Where the shell keeps its files.</summary>
public sealed record AutoSystemPaths
{
    /// <summary>Builds the default locations from the environment. Without <c>AUTOSYS_DATA</c> the data folder is the one of the machine,
    /// <c>/var/lib/auto-system</c>, when it exists, so that a command run by hand works on the same files as the services, and otherwise a
    /// folder of the user's own.</summary>
    /// <param name="read">Gets an environment variable, the process's own when null.</param>
    /// <param name="exists">Tells whether a folder exists, asking the file system when null.</param>
    public static AutoSystemPaths FromEnvironment(Func<string, string?>? read = null, Func<string, bool>? exists = null)
    {
        read ??= Environment.GetEnvironmentVariable;
        exists ??= Directory.Exists;
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string machine = "/var/lib/auto-system";
        string data = read("AUTOSYS_DATA")
            ?? (exists(machine) ? machine : Path.Combine(string.IsNullOrEmpty(local) || local == "/" ? Path.GetTempPath() : local, "auto-system"));
        string runtime = read("XDG_RUNTIME_DIR") ?? "/run/auto-system";
        return new AutoSystemPaths
        {
            DataDirectory = data,
            SetupDirectory = read("AUTOSYS_SETUP") ?? "/usr/share/auto-system/setup",
            CompositorSocket = read("AUTOSYS_IPC_SOCKET") ?? Path.Combine(runtime, "auto-system.sock"),
            RuntimeDirectory = runtime,
            TmuxConfig = read("AUTOSYS_TMUX_CONF") ?? "/etc/auto-system/tmux.conf",
        };
    }

    /// <summary>Gets the folder for state that survives restarts, such as setup progress and session names.</summary>
    public required string DataDirectory { get; init; }

    /// <summary>Gets the folder with the setup instruction files.</summary>
    public required string SetupDirectory { get; init; }

    /// <summary>Gets the compositor's control socket.</summary>
    public required string CompositorSocket { get; init; }

    /// <summary>Gets the runtime folder where the compositor leaves markers about how the display started.</summary>
    public string RuntimeDirectory { get; init; } = "/run/auto-system";

    /// <summary>Gets the tmux configuration used by the terminals.</summary>
    public string? TmuxConfig { get; init; }

    /// <summary>Gets the file recording the setup progress.</summary>
    public string SetupState => Path.Combine(DataDirectory, "setup-state.json");

    /// <summary>Gets the file with the API keys of the providers.</summary>
    public string AgentSettings => Path.Combine(DataDirectory, "agent.json");

    /// <summary>Gets the file with the agents and the default agent.</summary>
    public string Agents => Path.Combine(DataDirectory, "agents.json");

    /// <summary>Gets the file recording which agent each session runs with.</summary>
    public string SessionAgents => Path.Combine(DataDirectory, "session-agents.json");

    /// <summary>Gets the file with the names of agent sessions.</summary>
    public string SessionNames => Path.Combine(DataDirectory, "session-names.json");

    /// <summary>Gets the file that exists once the user has seen the introduction slides.</summary>
    public string TourFile => Path.Combine(DataDirectory, "tour-seen");

    /// <summary>Gets the file recording which agent sessions are completed.</summary>
    public string SessionStates => Path.Combine(DataDirectory, "session-states.json");

    /// <summary>Gets the folder with the agent's notes about this computer, its user and the rules the user set.</summary>
    public string ContextDirectory => Path.Combine(DataDirectory, "context");

    /// <summary>Gets the file with the questions that wait for an answer.</summary>
    public string Questions => Path.Combine(DataDirectory, "questions.json");

    /// <summary>Gets the file recording which sessions have an agent at work.</summary>
    public string Turns => Path.Combine(DataDirectory, "turns.json");

    /// <summary>Gets the file with the standing requests.</summary>
    public string Standing => Path.Combine(DataDirectory, "standing.json");

    /// <summary>Gets the folder with the instructions and tools that were added to every session.</summary>
    public string ExtensionDirectory => Path.Combine(DataDirectory, "extensions");

    /// <summary>Gets the file with the hash of the password that unlocks the computer; there is no password when it does not exist.</summary>
    public string LockFile => Path.Combine(DataDirectory, "lock");
}
