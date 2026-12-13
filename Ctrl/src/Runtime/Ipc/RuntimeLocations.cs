#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Resolves where the runtime socket, lock and files live.
/// </summary>
internal interface IRuntimeLocations
{
    /// <summary>
    /// Gets the configuration file path.
    /// </summary>
    string ConfigurationFile { get; }

    /// <summary>
    /// Gets the folder of the runtime's saved state.
    /// </summary>
    string StateDirectory { get; }

    /// <summary>
    /// Checks a runtime name against <c>^[a-z0-9][a-z0-9-]{0,31}$</c>.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>Whether the name is valid.</returns>
    bool IsValidName(string name);

    /// <summary>
    /// Gets the socket path of a runtime and makes sure its folder exists privately.
    /// </summary>
    /// <param name="runtime">The runtime name.</param>
    /// <returns>The socket path.</returns>
    /// <exception cref="InvalidOperationException">The folder is unsafe or the path is too long for a Unix socket.</exception>
    string SocketPath(string runtime);

    /// <summary>
    /// Gets the lock file path of a runtime and makes sure its folder exists privately.
    /// </summary>
    /// <param name="runtime">The runtime name.</param>
    /// <returns>The lock path.</returns>
    string LockPath(string runtime);
}

/// <inheritdoc />
internal sealed class RuntimeLocations(IRuntimeFolders folders, IPeerCredentials credentials, Func<string, string?>? environment = null) : IRuntimeLocations
{
    private readonly Func<string, string?> read = environment ?? Environment.GetEnvironmentVariable;
    private readonly Regex namePattern = new("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);
    private readonly int socketPathLimit = 104;
    private readonly UnixFileMode privateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <inheritdoc />
    public string ConfigurationFile => Path.Combine(folders.ConfigurationHome, "ctrl", "config.json");

    /// <inheritdoc />
    public string StateDirectory => Path.Combine(folders.StateHome, "ctrl");

    /// <inheritdoc />
    public bool IsValidName(string name)
        => namePattern.IsMatch(name);

    /// <inheritdoc />
    public string SocketPath(string runtime)
    {
        string path = Path.Combine(SocketDirectory(), Validated(runtime) + ".sock");
        return path.Length >= socketPathLimit ? throw new InvalidOperationException($"The socket path '{path}' is too long for a Unix socket") : path;
    }

    /// <inheritdoc />
    public string LockPath(string runtime)
        => Path.Combine(SocketDirectory(), Validated(runtime) + ".lock");

    private string Validated(string runtime)
        => IsValidName(runtime) ? runtime : throw new InvalidOperationException($"'{runtime}' is not a valid runtime name");

    private string SocketDirectory()
    {
        string? runtimeDirectory = read("XDG_RUNTIME_DIR");
        if (!string.IsNullOrWhiteSpace(runtimeDirectory) && runtimeDirectory.StartsWith('/') && Directory.Exists(runtimeDirectory))
        {
            return Prepare(Path.Combine(runtimeDirectory.TrimEnd('/'), "ctrl"));
        }

        return Prepare($"/tmp/ctrl-{credentials.CurrentUser}");
    }

    private string Prepare(string directory)
    {
        if (new DirectoryInfo(directory).LinkTarget is not null)
        {
            throw new InvalidOperationException($"The runtime folder '{directory}' is a symbolic link");
        }

        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory, privateMode);
        }

        if (File.GetUnixFileMode(directory) != privateMode)
        {
            throw new InvalidOperationException($"The runtime folder '{directory}' is not private to the user (mode 0700)");
        }

        string probe = Path.Combine(directory, $".probe-{Environment.ProcessId}");
        try
        {
            using FileStream stream = new(probe, FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            throw new InvalidOperationException($"The runtime folder '{directory}' is not owned by the user", exception);
        }

        return directory;
    }
}
