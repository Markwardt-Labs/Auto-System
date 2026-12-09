namespace Markwardt.ControlScript;

/// <summary>
/// How a process ended.
/// </summary>
internal sealed record ProcessOutcome
{
    /// <summary>
    /// Gets the exit code (128 plus the signal number when a signal ended it).
    /// </summary>
    public required int ExitCode { get; init; }

    /// <summary>
    /// Gets the member name of <c>Signal</c> that ended the process, or <see langword="null" />.
    /// </summary>
    public string? Signal { get; init; }

    /// <summary>
    /// Gets the collected standard output.
    /// </summary>
    public string Output { get; init; } = string.Empty;

    /// <summary>
    /// Gets the collected error output.
    /// </summary>
    public string ErrorOutput { get; init; } = string.Empty;

    /// <summary>
    /// Gets how long the process ran.
    /// </summary>
    public TimeSpan Duration { get; init; }

    /// <summary>
    /// Gets whether the process was killed because its timeout elapsed.
    /// </summary>
    public bool TimedOut { get; init; }
}
