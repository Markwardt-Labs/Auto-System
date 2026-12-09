namespace Markwardt.ControlScript;

/// <summary>
/// The installed applications as freedesktop desktop entries, and the means to start one.
/// </summary>
internal interface IDesktopApplications
{
    /// <summary>
    /// Lists the applications a menu would show, sorted by name.
    /// </summary>
    /// <returns>The entries.</returns>
    IReadOnlyList<DesktopEntry> List();

    /// <summary>
    /// Finds a listed application by its identifier.
    /// </summary>
    /// <param name="identifier">The desktop entry id, with or without the <c>.desktop</c> suffix.</param>
    /// <returns>The entry, or <see langword="null" />.</returns>
    DesktopEntry? Find(string identifier);

    /// <summary>
    /// Finds the application a window belongs to.
    /// </summary>
    /// <param name="applicationName">The window's application name, its class on X11.</param>
    /// <param name="commandLine">The command line of the owning process, or <see langword="null" />.</param>
    /// <returns>The entry, or <see langword="null" />.</returns>
    DesktopEntry? ForWindow(string applicationName, string? commandLine);

    /// <summary>
    /// Starts an application with the desktop entry's own command, detached from the runtime.
    /// </summary>
    /// <param name="entry">A listed entry.</param>
    /// <param name="cancellation">Cancels the launch.</param>
    /// <returns>A task completing when the application was started.</returns>
    /// <exception cref="ScriptException">A <c>NotFoundError</c> when the program is missing, a <c>ValueError</c> for a malformed command or an <c>UnsupportedError</c> when no terminal emulator exists for a terminal application.</exception>
    ValueTask Launch(DesktopEntry entry, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="source">Reads the desktop entry files.</param>
/// <param name="parser">Parses them.</param>
/// <param name="exec">Splits the <c>Exec</c> values.</param>
/// <param name="runner">Starts processes.</param>
/// <param name="transport">Activates D-Bus activatable applications.</param>
/// <param name="clock">Expires the cache.</param>
/// <param name="environment">The runtime's environment.</param>
internal sealed class DesktopApplications(IDesktopEntrySource source, IDesktopEntryParser parser, IExecLine exec, IProcessRunner runner, IDbusTransport transport, IClock clock, IReadOnlyDictionary<string, string> environment) : IDesktopApplications
{
    private readonly Lock gate = new();
    private readonly TimeSpan lifetime = TimeSpan.FromSeconds(5);
    private readonly IChildProcessScope scope = new ChildProcessScope();
    private readonly string launcher = "\"$@\" </dev/null >/dev/null 2>&1 &";
    private readonly List<string[]> terminals = [["x-terminal-emulator", "-e"], ["gnome-terminal", "--"], ["konsole", "-e"], ["xfce4-terminal", "-x"], ["xterm", "-e"]];
    private List<DesktopEntry> cached = [];
    private TimeSpan? loaded;

    private IReadOnlyList<string> Locales()
    {
        string raw = environment.GetValueOrDefault("LC_ALL") ?? environment.GetValueOrDefault("LC_MESSAGES") ?? environment.GetValueOrDefault("LANG") ?? string.Empty;
        string text = raw.Split('.')[0];
        if (text.Length == 0 || text is "C" or "POSIX")
        {
            return [];
        }

        string modifier = string.Empty;
        int at = text.IndexOf('@', StringComparison.Ordinal);
        if (at >= 0)
        {
            modifier = text[at..];
            text = text[..at];
        }

        string language = text.Split('_')[0];
        List<string> result = [];
        if (text != language)
        {
            result.Add(text + modifier);
            result.Add(text);
        }

        if (modifier.Length > 0)
        {
            result.Add(language + modifier);
        }

        result.Add(language);
        return result;
    }

    private bool Shown(DesktopEntry entry)
    {
        if (entry.Hidden || entry.NoDisplay)
        {
            return false;
        }

        string[] current = (environment.GetValueOrDefault("XDG_CURRENT_DESKTOP") ?? string.Empty).Split(':', StringSplitOptions.RemoveEmptyEntries);
        if (entry.OnlyShowIn.Count > 0 && !entry.OnlyShowIn.Any(item => current.Contains(item, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (entry.NotShowIn.Any(item => current.Contains(item, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        return entry.TryExec.Length == 0 || runner.FindExecutable(entry.TryExec, environment.GetValueOrDefault("PATH")) is not null;
    }

    private IReadOnlyList<DesktopEntry> Load()
    {
        lock (gate)
        {
            if (loaded is TimeSpan at && clock.Monotonic - at < lifetime)
            {
                return cached;
            }

            IReadOnlyList<string> locales = Locales();
            List<DesktopEntry> entries = [];
            foreach (RawDesktopEntry raw in source.Read())
            {
                if (parser.Parse(raw.Id, raw.Path, raw.Text, locales) is { } entry && Shown(entry))
                {
                    entries.Add(entry);
                }
            }

            entries.Sort((left, right) =>
            {
                int byName = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName : string.CompareOrdinal(left.Id, right.Id);
            });
            cached = entries;
            loaded = clock.Monotonic;
            return cached;
        }
    }

    private string Base(string program)
        => Path.GetFileName(program.Trim()).ToLowerInvariant();

    private string Program(DesktopEntry entry)
    {
        IReadOnlyList<string>? parts = exec.Parse(entry.Exec, entry);
        return parts is { Count: > 0 } ? Base(parts[0]) : string.Empty;
    }

    private async ValueTask Activate(DesktopEntry entry, CancellationToken cancellation = default)
    {
        string name = entry.Id.EndsWith(".desktop", StringComparison.Ordinal) ? entry.Id[..^".desktop".Length] : entry.Id;
        string path = "/" + name.Replace('.', '/').Replace('-', '_');
        await transport.Call("Session", new DbusCall { Destination = name, Path = path, Interface = "org.freedesktop.Application", Member = "Activate", Arguments = [DbusValue.Array("{sv}", [])] }, cancellation);
    }

    /// <inheritdoc />
    public IReadOnlyList<DesktopEntry> List()
        => Load();

    /// <inheritdoc />
    public DesktopEntry? Find(string identifier)
    {
        string wanted = identifier.EndsWith(".desktop", StringComparison.Ordinal) ? identifier : identifier + ".desktop";
        return Load().FirstOrDefault(entry => entry.Id == wanted);
    }

    /// <inheritdoc />
    public DesktopEntry? ForWindow(string applicationName, string? commandLine)
    {
        IReadOnlyList<DesktopEntry> entries = Load();
        string name = applicationName.Trim();
        string process = commandLine is null ? string.Empty : Base(commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty);
        if (name.Length > 0)
        {
            DesktopEntry? byClass = entries.FirstOrDefault(entry => string.Equals(entry.StartupWindowClass, name, StringComparison.OrdinalIgnoreCase))
                ?? entries.FirstOrDefault(entry => string.Equals(entry.Id[..^".desktop".Length], name, StringComparison.OrdinalIgnoreCase))
                ?? entries.FirstOrDefault(entry => entry.Id.EndsWith("." + name + ".desktop", StringComparison.OrdinalIgnoreCase));
            if (byClass is not null)
            {
                return byClass;
            }
        }

        foreach (string candidate in new[] { name.ToLowerInvariant(), process }.Where(text => text.Length > 0))
        {
            DesktopEntry? byProgram = entries.FirstOrDefault(entry => Program(entry) == candidate);
            if (byProgram is not null)
            {
                return byProgram;
            }
        }

        return name.Length == 0 ? null : entries.FirstOrDefault(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public async ValueTask Launch(DesktopEntry entry, CancellationToken cancellation = default)
    {
        if (entry.Exec.Length == 0 && entry.DbusActivatable)
        {
            try
            {
                await Activate(entry, cancellation);
                return;
            }
            catch (DbusException exception)
            {
                throw ScriptException.ProcessError($"Cannot activate {entry.Id}: {exception.Message}");
            }
        }

        IReadOnlyList<string> command = exec.Parse(entry.Exec, entry) ?? throw ScriptException.ValueError($"The command of {entry.Id} is not valid");
        string? path = environment.GetValueOrDefault("PATH");
        string program = runner.FindExecutable(command[0], path) ?? throw ScriptException.NotFoundError($"The program '{command[0]}' of {entry.Id} is not installed");
        List<string> arguments = [program, .. command.Skip(1)];
        if (entry.Terminal)
        {
            string[]? terminal = terminals.FirstOrDefault(candidate => runner.FindExecutable(candidate[0], path) is not null);
            arguments = terminal is null
                ? throw ScriptException.UnsupportedError($"{entry.Id} needs a terminal emulator and none is installed", MapValue.Of([new("Capability", "Terminal")]))
                : [runner.FindExecutable(terminal[0], path)!, .. terminal.Skip(1), .. arguments];
        }

        string home = environment.GetValueOrDefault("HOME") ?? "/";
        string directory = entry.WorkingDirectory.Length > 0 && Directory.Exists(entry.WorkingDirectory) ? entry.WorkingDirectory : Directory.Exists(home) ? home : "/";
        Dictionary<string, string> variables = new(environment, StringComparer.Ordinal) { ["GIO_LAUNCHED_DESKTOP_FILE"] = entry.FilePath };
        ProcessOutcome outcome = await runner.Run(new ProcessSpec { Command = ["/bin/sh", "-c", launcher, "ctrl-launch", .. arguments], WorkingDirectory = directory, Environment = variables, Timeout = TimeSpan.FromSeconds(15), Detached = true }, scope, cancellation);
        if (outcome.ExitCode != 0)
        {
            throw ScriptException.ProcessError($"Cannot start {entry.Id}: {outcome.ErrorOutput.Trim()}");
        }
    }
}
