namespace Markwardt.AutoSystem;

/// <summary>Starts, lists and ends applications on behalf of the user and the agent.</summary>
public interface IAppLauncher
{
    /// <summary>Starts an application.</summary>
    /// <param name="name">A display name.</param>
    /// <param name="command">The program.</param>
    /// <param name="arguments">The arguments.</param>
    LaunchedApp Launch(string name, string command, IReadOnlyList<string> arguments);

    /// <summary>Lists the applications started by this launcher.</summary>
    IReadOnlyList<LaunchedApp> List();

    /// <summary>Runs a short command the way applications run (as the unprivileged user, with the display and audio session) and waits for its output.</summary>
    /// <param name="command">The program.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<ProcessResult> Run(string command, IReadOnlyList<string> arguments, CancellationToken cancellation = default);

    /// <summary>Ends an application.</summary>
    /// <param name="id">The application's identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> Close(int id, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class AppLauncher(IProcessRunner runner, Func<AppLaunchOptions> optionsProvider) : IAppLauncher
{
    private readonly Lock gate = new();
    private readonly Dictionary<int, (LaunchedApp App, Process Process)> apps = [];
    private int nextId;

    /// <inheritdoc />
    public LaunchedApp Launch(string name, string command, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo info = BuildStartInfo(command, arguments);
        Process process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {command}.");
        lock (gate)
        {
            int id = ++nextId;
            LaunchedApp app = new(id, name, string.Join(' ', [command, .. arguments]), process.Id, true);
            apps[id] = (app, process);
            return app;
        }
    }

    /// <inheritdoc />
    public async Task<ProcessResult> Run(string command, IReadOnlyList<string> arguments, CancellationToken cancellation = default)
    {
        ProcessStartInfo info = BuildStartInfo(command, arguments);
        return await runner.Run(info.FileName, info.ArgumentList, null, cancellation);
    }

    /// <inheritdoc />
    public IReadOnlyList<LaunchedApp> List()
    {
        lock (gate)
        {
            return [.. apps.Values.Select(entry => entry.App with { Running = !entry.Process.HasExited })];
        }
    }

    /// <inheritdoc />
    public async Task<bool> Close(int id, CancellationToken cancellation = default)
    {
        Process process;
        lock (gate)
        {
            if (!apps.TryGetValue(id, out (LaunchedApp App, Process Process) entry))
            {
                return false;
            }

            process = entry.Process;
        }

        if (process.HasExited)
        {
            return true;
        }

        if (optionsProvider().AppsUser is null)
        {
            process.Kill(entireProcessTree: true);
        }
        else
        {
            await runner.Run("sudo", ["-n", "pkill", "-TERM", "-P", process.Id.ToString(CultureInfo.InvariantCulture)], null, cancellation);
            await runner.Run("sudo", ["-n", "kill", "-TERM", process.Id.ToString(CultureInfo.InvariantCulture)], null, cancellation);
        }

        return true;
    }

    internal ProcessStartInfo BuildStartInfo(string command, IReadOnlyList<string> arguments)
    {
        AppLaunchOptions options = optionsProvider();
        // The accessibility variables let the agent read and operate the controls of what it starts.
        List<string> environment = ["GTK_THEME=Adwaita:dark", "ADW_DEBUG_COLOR_SCHEME=prefer-dark", "QT_STYLE_OVERRIDE=Fusion", "GNOME_ACCESSIBILITY=1", "QT_LINUX_ACCESSIBILITY_ALWAYS_ON=1"];
        if (options.WaylandDisplay is not null)
        {
            environment.Add($"WAYLAND_DISPLAY={options.WaylandDisplay}");
        }

        if (options.XDisplay is not null)
        {
            environment.Add($"DISPLAY={options.XDisplay}");
        }

        if (options.RuntimeDirectory is not null)
        {
            environment.Add($"XDG_RUNTIME_DIR={options.RuntimeDirectory}");
            if (options.AppsUser is not null)
            {
                environment.Add($"DBUS_SESSION_BUS_ADDRESS=unix:path={options.RuntimeDirectory}/bus");
            }
        }

        ProcessStartInfo info = new() { UseShellExecute = false, CreateNoWindow = true };
        if (options.AppsUser is null)
        {
            info.FileName = command;
            foreach (string argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }

            foreach (string pair in environment)
            {
                int split = pair.IndexOf('=', StringComparison.Ordinal);
                info.Environment[pair[..split]] = pair[(split + 1)..];
            }

            return info;
        }

        info.FileName = "sudo";
        foreach (string argument in new[] { "-n", "-u", options.AppsUser!, "env" }.Concat(environment).Append(command).Concat(arguments))
        {
            info.ArgumentList.Add(argument);
        }

        return info;
    }
}
