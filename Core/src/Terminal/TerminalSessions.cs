namespace Markwardt.AutoSystem;

/// <summary>The terminals of the control screen: tmux sessions that survive the shell restarting.</summary>
public interface ITerminalSessions
{
    /// <summary>Lists the sessions.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<TerminalSessionInfo>> List(CancellationToken cancellation = default);

    /// <summary>Creates a detached session and returns its name.</summary>
    /// <param name="name">The wanted name, or null to pick the next free "terminal N".</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Create(string? name = null, CancellationToken cancellation = default);

    /// <summary>Renames a session.</summary>
    /// <param name="name">The current name.</param>
    /// <param name="newName">The new name.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> Rename(string name, string newName, CancellationToken cancellation = default);

    /// <summary>Kills a session.</summary>
    /// <param name="name">The session name.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> Delete(string name, CancellationToken cancellation = default);

    /// <summary>Gives the command that attaches a pseudo-terminal to a session.</summary>
    /// <param name="name">The session name.</param>
    PtyCommand Attach(string name);
}

/// <inheritdoc />
public sealed class TerminalSessions(IProcessRunner runner, IReadOnlyList<string>? prefix = null, string? configPath = null) : ITerminalSessions
{
    internal static TerminalSessionInfo? Parse(string line)
    {
        string[] fields = line.Split('|', 4);
        if (fields.Length < 4 || !int.TryParse(fields[0], CultureInfo.InvariantCulture, out int windows) || !long.TryParse(fields[2], CultureInfo.InvariantCulture, out long created))
        {
            return null;
        }

        return new TerminalSessionInfo(fields[3], windows, fields[1] != "0", DateTimeOffset.FromUnixTimeSeconds(created));
    }

    private readonly IReadOnlyList<string> prefix = prefix ?? ["sudo", "-n"];

    /// <inheritdoc />
    public async Task<IReadOnlyList<TerminalSessionInfo>> List(CancellationToken cancellation = default)
    {
        ProcessResult result = await Tmux(["list-sessions", "-F", "#{session_windows}|#{session_attached}|#{session_created}|#{session_name}"], cancellation);
        if (!result.Succeeded)
        {
            return [];
        }

        return [.. result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Parse).OfType<TerminalSessionInfo>()];
    }

    /// <inheritdoc />
    public async Task<string> Create(string? name = null, CancellationToken cancellation = default)
    {
        string chosen = name ?? await NextName(cancellation);
        ProcessResult result = await Tmux(["new-session", "-d", "-s", chosen], cancellation);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"tmux could not create the session: {result.Error.Trim()}");
        }

        return chosen;
    }

    /// <inheritdoc />
    public async Task<bool> Rename(string name, string newName, CancellationToken cancellation = default)
        => (await Tmux(["rename-session", "-t", $"={name}", newName], cancellation)).Succeeded;

    /// <inheritdoc />
    public async Task<bool> Delete(string name, CancellationToken cancellation = default)
        => (await Tmux(["kill-session", "-t", $"={name}"], cancellation)).Succeeded;

    /// <inheritdoc />
    public PtyCommand Attach(string name)
    {
        List<string> arguments = [.. prefix.Skip(1)];
        arguments.AddRange(["tmux", "-u"]);
        if (configPath is not null && File.Exists(configPath))
        {
            arguments.AddRange(["-f", configPath]);
        }

        arguments.AddRange(["new-session", "-A", "-s", name]);
        return new PtyCommand(prefix.Count > 0 ? prefix[0] : "tmux", prefix.Count > 0 ? arguments : arguments.Skip(1).ToList());
    }

    private async Task<string> NextName(CancellationToken cancellation)
    {
        HashSet<string> existing = [.. (await List(cancellation)).Select(s => s.Name)];
        for (int i = 1; ; i++)
        {
            string candidate = $"terminal {i}";
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private async Task<ProcessResult> Tmux(IEnumerable<string> arguments, CancellationToken cancellation)
    {
        List<string> all = [.. prefix.Skip(1), "tmux", "-u"];
        if (configPath is not null && File.Exists(configPath))
        {
            all.AddRange(["-f", configPath]);
        }

        all.AddRange(arguments);
        return await runner.Run(prefix.Count > 0 ? prefix[0] : "tmux", prefix.Count > 0 ? all : all.Skip(1), null, cancellation);
    }
}
