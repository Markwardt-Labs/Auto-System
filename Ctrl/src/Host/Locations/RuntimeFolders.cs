namespace Markwardt.ControlScript;

/// <summary>
/// The folders the runtime itself uses and the user's home, which the storage paths are built from.
/// </summary>
internal interface IRuntimeFolders
{
    /// <summary>
    /// Gets the user's home directory.
    /// </summary>
    string HomeDirectory { get; }

    /// <summary>
    /// Gets <c>$XDG_CONFIG_HOME</c>.
    /// </summary>
    string ConfigurationHome { get; }

    /// <summary>
    /// Gets <c>$XDG_DATA_HOME</c>.
    /// </summary>
    string DataHome { get; }

    /// <summary>
    /// Gets <c>$XDG_CACHE_HOME</c>.
    /// </summary>
    string CacheHome { get; }

    /// <summary>
    /// Gets <c>$XDG_STATE_HOME</c>.
    /// </summary>
    string StateHome { get; }
}

/// <summary>
/// The folders of the running user, from the XDG variables.
/// </summary>
/// <param name="variables">Reads environment variables; <see langword="null" /> for the process environment.</param>
internal sealed class SystemRuntimeFolders(Func<string, string?>? variables = null) : IRuntimeFolders
{
    private readonly Func<string, string?> read = variables ?? Environment.GetEnvironmentVariable;

    /// <inheritdoc />
    public string HomeDirectory => string.IsNullOrWhiteSpace(read("HOME")) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : read("HOME")!.TrimEnd('/');

    /// <inheritdoc />
    public string ConfigurationHome => Folder("XDG_CONFIG_HOME", ".config");

    /// <inheritdoc />
    public string DataHome => Folder("XDG_DATA_HOME", ".local/share");

    /// <inheritdoc />
    public string CacheHome => Folder("XDG_CACHE_HOME", ".cache");

    /// <inheritdoc />
    public string StateHome => Folder("XDG_STATE_HOME", ".local/state");


    private string Folder(string variable, string fallback)
    {
        string? value = read(variable);
        return string.IsNullOrWhiteSpace(value) || !value.StartsWith('/') ? Path.Combine(HomeDirectory, fallback) : value.TrimEnd('/');
    }
}
