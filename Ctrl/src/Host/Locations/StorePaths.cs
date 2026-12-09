#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Where the data store file and the per-application folders live for one runtime.
/// </summary>
internal interface IStorePaths
{
    /// <summary>
    /// Gets the runtime name, which names the store file.
    /// </summary>
    string RuntimeName { get; }

    /// <summary>
    /// Gets the path of the SQLite store file, <c>$XDG_DATA_HOME/ctrl/store/&lt;runtime&gt;.db</c>.
    /// </summary>
    string StoreFile { get; }

    /// <summary>
    /// Gets the application's data folder, created with mode <c>0700</c>.
    /// </summary>
    /// <param name="application">The <c>application</c> name.</param>
    /// <returns>The absolute folder.</returns>
    string DataDirectory(string application);

    /// <summary>
    /// Gets the application's cache folder, created with mode <c>0700</c>.
    /// </summary>
    /// <param name="application">The <c>application</c> name.</param>
    /// <returns>The absolute folder.</returns>
    string CacheDirectory(string application);

    /// <summary>
    /// Gets the application's configuration folder, created with mode <c>0700</c>.
    /// </summary>
    /// <param name="application">The <c>application</c> name.</param>
    /// <returns>The absolute folder.</returns>
    string ConfigurationDirectory(string application);
}

/// <summary>
/// The default store paths, derived from the XDG folders.
/// </summary>
/// <param name="folders">The runtime's folders.</param>
/// <param name="runtimeName">The runtime name.</param>
internal sealed class StorePaths(IRuntimeFolders folders, string runtimeName = "default") : IStorePaths
{
    private readonly HashSet<string> reserved = new(["ctrl", "autostart", "systemd", "applications", "dbus-1", "environment.d", "fish", "keyrings", "gnupg"], StringComparer.Ordinal);
    private readonly UnixFileMode privateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <inheritdoc />
    public string RuntimeName { get; } = runtimeName;

    /// <inheritdoc />
    public string StoreFile => Path.Combine(folders.DataHome, "ctrl", "store", $"{RuntimeName}.db");

    private string Folder(string root, string application)
    {
        string name = new([.. application.Select(character => char.IsLetterOrDigit(character) || character is '.' or '_' or '-' ? character : '_')]);
        if (name.Length == 0 || name.StartsWith('.') || reserved.Contains(name))
        {
            throw ScriptException.ValueError($"The application name '{application}' cannot name a folder");
        }

        string path = Path.Combine(root, name);
        Directory.CreateDirectory(root);
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path, privateMode);
        }

        return path;
    }

    /// <inheritdoc />
    public string DataDirectory(string application)
        => Folder(folders.DataHome, application);

    /// <inheritdoc />
    public string CacheDirectory(string application)
        => Folder(folders.CacheHome, application);

    /// <inheritdoc />
    public string ConfigurationDirectory(string application)
        => Folder(folders.ConfigurationHome, application);
}
