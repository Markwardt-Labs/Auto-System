namespace Markwardt.ControlScript;

/// <summary>
/// The rules for paths that need more than <c>ReadFiles</c> or <c>WriteFiles</c>: the runtime's own folders, trusted folders, autostart and desktop entries, shell start-up files and secrets.
/// </summary>
internal interface IProtectedLocations
{
    /// <summary>
    /// Lists the permissions beyond <c>WriteFiles</c> that writing, removing or moving a path needs.
    /// </summary>
    /// <param name="absolutePath">A normalized absolute path.</param>
    /// <returns>Permission names such as <c>Shell</c> and <c>RunScripts</c>, empty for an ordinary path.</returns>
    IReadOnlyList<string> RequiredForWrite(string absolutePath);

    /// <summary>
    /// Lists the permissions beyond <c>ReadFiles</c> that reading a path needs.
    /// </summary>
    /// <param name="absolutePath">A normalized absolute path.</param>
    /// <returns>Permission names such as <c>Shell</c>, empty for an ordinary path.</returns>
    IReadOnlyList<string> RequiredForRead(string absolutePath);
}

/// <summary>
/// The default protected location rules.
/// </summary>
/// <param name="folders">The runtime's folders.</param>
internal sealed class ProtectedLocations(IRuntimeFolders folders) : IProtectedLocations
{
    private readonly string[] shellStartupFiles =
    [
        ".bashrc", ".bash_profile", ".bash_login", ".bash_logout", ".profile", ".zshrc", ".zshenv", ".zprofile", ".zlogin", ".zlogout",
        ".xprofile", ".xinitrc", ".xsessionrc", ".pam_environment", ".config/fish/config.fish", ".config/environment.d",
    ];

    private readonly string[] secretFolders =
    [
        ".ssh", ".gnupg", ".password-store", ".local/share/keyrings", ".local/share/kwalletd", ".mozilla", ".config/mozilla", ".config/google-chrome", ".config/chromium", ".config/BraveSoftware",
        ".config/microsoft-edge", ".config/vivaldi", ".config/opera", ".var/app/org.mozilla.firefox", ".var/app/com.google.Chrome", ".var/app/org.chromium.Chromium", "snap/firefox", "snap/chromium",
    ];

    private bool IsWithin(string folder, string path)
    {
        string trimmed = folder.Length > 1 ? folder.TrimEnd('/') : folder;
        return path == trimmed || path.StartsWith(trimmed + "/", StringComparison.Ordinal);
    }

    private string Home(string relative)
        => Path.Combine(folders.HomeDirectory, relative);

    private bool IsRuntimeFolder(string path)
        => folders.RuntimeDirectories.Any(folder => IsWithin(folder, path)) || IsWithin(Path.Combine(folders.ConfigurationHome, "ctrl"), path);

    private bool IsSecret(string path)
        => secretFolders.Any(folder => IsWithin(Home(folder), path)) || IsWithin(Path.Combine(folders.ConfigurationHome, "BraveSoftware"), path);

    /// <inheritdoc />
    public IReadOnlyList<string> RequiredForWrite(string absolutePath)
    {
        string path = absolutePath.Length > 1 ? absolutePath.TrimEnd('/') : absolutePath;
        List<string> needed = [];
        bool protectedPath = IsRuntimeFolder(path)
            || folders.TrustedDirectories.Any(folder => IsWithin(folder, path))
            || IsWithin(Path.Combine(folders.ConfigurationHome, "autostart"), path)
            || IsWithin("/etc/xdg/autostart", path)
            || IsWithin(Path.Combine(folders.DataHome, "applications"), path)
            || IsWithin("/usr/share/applications", path)
            || IsWithin("/usr/local/share/applications", path)
            || IsWithin(Path.Combine(folders.ConfigurationHome, "systemd"), path)
            || IsWithin(Path.Combine(folders.DataHome, "dbus-1"), path)
            || path.EndsWith(".desktop", StringComparison.Ordinal)
            || shellStartupFiles.Any(file => IsWithin(Home(file), path))
            || IsSecret(path);
        if (protectedPath)
        {
            needed.Add("Shell");
        }

        if (path.EndsWith(".ctrl", StringComparison.Ordinal))
        {
            needed.Add("RunScripts");
        }

        return needed;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> RequiredForRead(string absolutePath)
    {
        string path = absolutePath.Length > 1 ? absolutePath.TrimEnd('/') : absolutePath;
        return IsSecret(path) || IsRuntimeFolder(path) ? ["Shell"] : [];
    }
}
