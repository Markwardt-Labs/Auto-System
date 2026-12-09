namespace Markwardt.ControlScript;

/// <summary>
/// Starts operating system processes.
/// </summary>
internal interface IProcessStarter
{
    /// <summary>
    /// Starts a process.
    /// </summary>
    /// <param name="info">How to start it.</param>
    /// <returns>The process, or null when none was started.</returns>
    /// <exception cref="InvalidOperationException">The file name is empty.</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">The file cannot be started.</exception>
    Process? Start(ProcessStartInfo info);
}

/// <inheritdoc />
internal sealed class ProcessStarter : IProcessStarter
{
    /// <inheritdoc />
    public Process? Start(ProcessStartInfo info)
        => Process.Start(info);
}
