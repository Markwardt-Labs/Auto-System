namespace Markwardt.ControlScript;

/// <summary>
/// Starts a detached runtime process from this same executable.
/// </summary>
internal interface IDaemonLauncher
{
    /// <summary>
    /// Starts <c>ctrl daemon --foreground</c> detached from this process and returns without waiting for it.
    /// </summary>
    /// <param name="runtime">The runtime name.</param>
    /// <param name="start">How to start it.</param>
    /// <exception cref="RuntimeUnreachableException">The process could not be started.</exception>
    void Launch(string runtime, RuntimeStart start);
}

/// <inheritdoc />
internal sealed class DaemonLauncher(ICommandEnvironment environment, IProcessStarter starter) : IDaemonLauncher
{
    private readonly string[] inherited =
    [
        "HOME", "USER", "LOGNAME", "PATH", "LANG", "LANGUAGE", "TERM", "TMPDIR", "SHELL",
        "XDG_RUNTIME_DIR", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", "XDG_CACHE_HOME", "XDG_CONFIG_DIRS", "XDG_DATA_DIRS",
        "XDG_SESSION_TYPE", "XDG_SESSION_ID", "XDG_CURRENT_DESKTOP", "XDG_SESSION_DESKTOP",
        "DISPLAY", "WAYLAND_DISPLAY", "XAUTHORITY", "DBUS_SESSION_BUS_ADDRESS",
        "AUTOSYS_DATA", "AUTOSYS_SETUP", "AUTOSYS_IPC_SOCKET", "AUTOSYS_TMUX_CONF", "AUTOSYS_APPS_USER", "AUTOSYS_WAYLAND_DISPLAY", "AUTOSYS_APPS_RUNTIME",
        "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_ARM64", "DOTNET_BUNDLE_EXTRACT_BASE_DIR", "LD_LIBRARY_PATH",
    ];

    /// <inheritdoc />
    public void Launch(string runtime, RuntimeStart start)
    {
        (string program, List<string> prefix) = Executable();
        List<string> arguments = [.. prefix, "daemon", "--foreground", "--runtime", runtime];
        if (start.Headless)
        {
            arguments.Add("--headless");
        }

        foreach (string permission in start.Allow)
        {
            arguments.Add("--allow");
            arguments.Add(permission);
        }

        ProcessStartInfo info = new() { FileName = program, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        if (File.Exists("/usr/bin/setsid"))
        {
            info.FileName = "/usr/bin/setsid";
            info.ArgumentList.Add("--fork");
            info.ArgumentList.Add(program);
        }

        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment.Clear();
        foreach (string name in inherited)
        {
            if (environment.Variable(name) is { } value)
            {
                info.Environment[name] = value;
            }
        }

        try
        {
            using Process? process = starter.Start(info);
            if (process is null)
            {
                throw new RuntimeUnreachableException("The runtime process could not be started");
            }

            process.StandardInput.Close();
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            throw new RuntimeUnreachableException($"The runtime process could not be started: {exception.Message}");
        }
    }

    private (string Program, List<string> Prefix) Executable()
    {
        string path = Environment.ProcessPath ?? throw new RuntimeUnreachableException("The path of this executable is unknown");
        if (Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.Ordinal) && Environment.GetCommandLineArgs() is [_, ..] arguments && arguments[0].EndsWith(".dll", StringComparison.Ordinal) && arguments[0] is { Length: > 0 } entry)
        {
            return (path, [entry]);
        }

        return (path, []);
    }
}
