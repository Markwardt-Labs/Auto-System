namespace Markwardt.ControlScript;

/// <summary>
/// A failure the runtime should log: a task that failed without anyone waiting for it, or an error raised by a timer, service, effect or binding.
/// </summary>
internal sealed record TaskFailure
{
    /// <summary>
    /// Gets the name of the task or entity that failed.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the error.
    /// </summary>
    public required Exception Error { get; init; }

    /// <summary>
    /// Gets the failed task, or <see langword="null" /> when the failure did not come from a task.
    /// </summary>
    public TaskHandle? Handle { get; init; }
}
