namespace Markwardt.ControlScript;

/// <summary>
/// Opens a file or URL with the user's default application.
/// </summary>
internal interface IDesktopOpener
{
    /// <summary>
    /// Opens a target.
    /// </summary>
    /// <param name="target">An absolute file path or a URL.</param>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>A task completing when the opener was started.</returns>
    ValueTask Open(string target, CancellationToken cancellation = default);
}

/// <summary>
/// Opens targets with <c>xdg-open</c>.
/// </summary>
/// <param name="runner">Starts the process.</param>
/// <param name="folders">The runtime folders, for the environment.</param>
internal sealed class XdgDesktopOpener(IProcessRunner runner, IRuntimeFolders folders) : IDesktopOpener
{
    /// <inheritdoc />
    public ValueTask Open(string target, CancellationToken cancellation = default)
    {
        string executable = runner.FindExecutable("xdg-open") ?? throw ScriptException.UnsupportedError("xdg-open is not installed, so nothing can be opened with the default application");
        Dictionary<string, string> environment = [];
        foreach (string name in new[] { "HOME", "PATH", "DISPLAY", "WAYLAND_DISPLAY", "DBUS_SESSION_BUS_ADDRESS", "XDG_RUNTIME_DIR", "XDG_CURRENT_DESKTOP", "XDG_DATA_DIRS", "XDG_SESSION_TYPE" })
        {
            if (Environment.GetEnvironmentVariable(name) is string value)
            {
                environment[name] = value;
            }
        }

        environment.TryAdd("HOME", folders.HomeDirectory);
        ProcessSpec spec = new() { Command = [executable, target], WorkingDirectory = folders.HomeDirectory, Environment = environment, Detached = true };
        runner.Start(spec, new ChildProcessScope());
        return ValueTask.CompletedTask;
    }
}
