namespace Markwardt.AutoSystem;

/// <summary>Restarts or powers off the machine.</summary>
public interface IPowerController
{
    /// <summary>Restarts the machine.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Reboot(CancellationToken cancellation = default);

    /// <summary>Powers the machine off.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task PowerOff(CancellationToken cancellation = default);

    /// <summary>Suspends the machine to memory.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Suspend(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class PowerController(IProcessRunner runner) : IPowerController
{
    /// <inheritdoc />
    public async Task Reboot(CancellationToken cancellation = default)
        => await runner.Run("sudo", ["-n", "systemctl", "reboot"], null, cancellation);

    /// <inheritdoc />
    public async Task PowerOff(CancellationToken cancellation = default)
        => await runner.Run("sudo", ["-n", "systemctl", "poweroff"], null, cancellation);

    /// <inheritdoc />
    public async Task Suspend(CancellationToken cancellation = default)
        => await runner.Run("sudo", ["-n", "systemctl", "suspend"], null, cancellation);
}
