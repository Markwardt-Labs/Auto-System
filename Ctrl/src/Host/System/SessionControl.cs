namespace Markwardt.ControlScript;

/// <summary>
/// Locks, suspends, powers off and reboots the machine through the login manager.
/// </summary>
internal interface ISessionControl
{
    /// <summary>
    /// Locks the user's session.
    /// </summary>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>A task completing when the request was made.</returns>
    ValueTask Lock(CancellationToken cancellation = default);

    /// <summary>
    /// Suspends the machine.
    /// </summary>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>A task completing when the request was made.</returns>
    ValueTask Suspend(CancellationToken cancellation = default);

    /// <summary>
    /// Powers the machine off.
    /// </summary>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>A task completing when the request was made.</returns>
    ValueTask PowerOff(CancellationToken cancellation = default);

    /// <summary>
    /// Reboots the machine.
    /// </summary>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>A task completing when the request was made.</returns>
    ValueTask Reboot(CancellationToken cancellation = default);
}

/// <summary>
/// Session control by running <c>loginctl lock-session</c> and <c>systemctl suspend|poweroff|reboot</c>.
/// </summary>
/// <param name="runner">Runs the commands.</param>
/// <param name="folders">The runtime folders, for the environment of the commands.</param>
internal sealed class LoginctlSessionControl(IProcessRunner runner, IRuntimeFolders folders) : ISessionControl
{
    private async ValueTask Run(string[] command, CancellationToken cancellation = default)
    {
        ProcessSpec spec = new()
        {
            Command = command,
            WorkingDirectory = folders.HomeDirectory,
            Environment = new Dictionary<string, string> { ["PATH"] = "/usr/sbin:/usr/bin:/sbin:/bin", ["HOME"] = folders.HomeDirectory },
            Timeout = TimeSpan.FromSeconds(30),
        };
        ProcessOutcome outcome = await runner.Run(spec, new ChildProcessScope(), cancellation);
        if (outcome.ExitCode != 0)
        {
            throw ScriptException.ProcessError($"'{string.Join(' ', command)}' failed with code {outcome.ExitCode}: {outcome.ErrorOutput.Trim()}");
        }
    }

    /// <inheritdoc />
    public ValueTask Lock(CancellationToken cancellation = default)
        => Run(["loginctl", "lock-session"], cancellation);

    /// <inheritdoc />
    public ValueTask Suspend(CancellationToken cancellation = default)
        => Run(["systemctl", "suspend"], cancellation);

    /// <inheritdoc />
    public ValueTask PowerOff(CancellationToken cancellation = default)
        => Run(["systemctl", "poweroff"], cancellation);

    /// <inheritdoc />
    public ValueTask Reboot(CancellationToken cancellation = default)
        => Run(["systemctl", "reboot"], cancellation);
}
