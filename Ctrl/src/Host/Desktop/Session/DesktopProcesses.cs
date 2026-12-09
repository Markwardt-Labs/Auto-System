namespace Markwardt.ControlScript;

/// <summary>
/// Reads facts about the processes that own windows.
/// </summary>
internal interface IDesktopProcesses
{
    /// <summary>
    /// Gets the id of this runtime's own process, whose windows are marked as own.
    /// </summary>
    int OwnProcessId { get; }

    /// <summary>
    /// Reads the command line of a process.
    /// </summary>
    /// <param name="processId">The process id.</param>
    /// <returns>The arguments joined by spaces, or <see langword="null" /> when the process is gone or unreadable.</returns>
    string? CommandLine(int processId);
}

/// <inheritdoc />
/// <param name="root">The folder that stands for <c>/</c> when reading <c>/proc</c>.</param>
internal sealed class DesktopProcesses(string root = "/") : IDesktopProcesses
{
    /// <inheritdoc />
    public int OwnProcessId { get; } = Environment.ProcessId;

    /// <inheritdoc />
    public string? CommandLine(int processId)
    {
        if (processId <= 0)
        {
            return null;
        }

        try
        {
            string text = File.ReadAllText(Path.Combine(root, "proc", processId.ToString(CultureInfo.InvariantCulture), "cmdline"));
            return text.Length == 0 ? null : string.Join(' ', text.Split('\0', StringSplitOptions.RemoveEmptyEntries));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
