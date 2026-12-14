namespace Markwardt.AutoSystem;

/// <summary>Saves the state of the system and goes back to it. Only a system on a file system with snapshots (btrfs) can.</summary>
public interface ISnapshots
{
    /// <summary>Saves the present state.</summary>
    /// <param name="label">What it is saved before.</param>
    /// <param name="session">The session about to work, or null.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The snapshot, or null when this system cannot take one.</returns>
    Task<Snapshot?> Take(string label, string? session = null, CancellationToken cancellation = default);

    /// <summary>Lists the snapshots, newest first; empty when this system cannot take any.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<Snapshot>> List(CancellationToken cancellation = default);

    /// <summary>Describes what changed since a snapshot: packages, system settings and shell scripts.</summary>
    /// <param name="id">The snapshot.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <exception cref="InvalidOperationException">There is no such snapshot.</exception>
    Task<string> Changes(string id, CancellationToken cancellation = default);

    /// <summary>Makes the next start of the computer use the system as a snapshot saved it. The user's files stay as they are.</summary>
    /// <param name="id">The snapshot.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <exception cref="InvalidOperationException">The system could not be put back.</exception>
    Task Restore(string id, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="runner">Runs the snapshot program.</param>
/// <param name="program">The snapshot program, which is run as root.</param>
public sealed class Snapshots(IProcessRunner runner, string program = "/usr/libexec/auto-system/snapshot") : ISnapshots
{
    /// <inheritdoc />
    public async Task<Snapshot?> Take(string label, string? session = null, CancellationToken cancellation = default)
    {
        if (!File.Exists(program))
        {
            return null;
        }

        ProcessResult result = await Run(["take", label.ReplaceLineEndings(" "), session ?? string.Empty], cancellation);
        return result.ExitCode == 0 ? Parse(result.Output).FirstOrDefault() : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Snapshot>> List(CancellationToken cancellation = default)
    {
        if (!File.Exists(program))
        {
            return [];
        }

        ProcessResult result = await Run(["list"], cancellation);
        return result.ExitCode == 0 ? [.. Parse(result.Output).OrderByDescending(snapshot => snapshot.Id, StringComparer.Ordinal)] : [];
    }

    /// <inheritdoc />
    public async Task<string> Changes(string id, CancellationToken cancellation = default)
        => (await Require(["changes", id], cancellation)).Output.Trim();

    /// <inheritdoc />
    public async Task Restore(string id, CancellationToken cancellation = default)
        => await Require(["restore", id], cancellation);

    private Task<ProcessResult> Run(IReadOnlyList<string> arguments, CancellationToken cancellation)
        => runner.Run("sudo", ["-n", program, .. arguments], cancellation: cancellation);

    private async Task<ProcessResult> Require(IReadOnlyList<string> arguments, CancellationToken cancellation)
    {
        ProcessResult result = await Run(arguments, cancellation);
        return result.ExitCode == 0 ? result : throw new InvalidOperationException(result.Error.Trim() is { Length: > 0 } error ? error : "The snapshot program failed.");
    }

    // One line per snapshot: identifier, unix time, session and label, separated by tabs.
    private IEnumerable<Snapshot> Parse(string output)
    {
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = line.Split('\t', 4);
            if (parts.Length == 4 && long.TryParse(parts[1], out long seconds))
            {
                yield return new() { Id = parts[0], Taken = DateTimeOffset.FromUnixTimeSeconds(seconds), Session = parts[2].Length == 0 ? null : parts[2], Label = parts[3] };
            }
        }
    }
}
