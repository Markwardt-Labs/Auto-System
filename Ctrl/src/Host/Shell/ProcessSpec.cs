namespace Markwardt.ControlScript;

/// <summary>
/// Everything needed to start one process: what to run and how.
/// </summary>
internal sealed record ProcessSpec
{
    /// <summary>
    /// Gets the program and its arguments, run directly (a command given as text becomes <c>/bin/sh -c text</c>).
    /// </summary>
    public required IReadOnlyList<string> Command { get; init; }

    /// <summary>
    /// Gets the absolute working directory.
    /// </summary>
    public required string WorkingDirectory { get; init; }

    /// <summary>
    /// Gets the complete environment of the process.
    /// </summary>
    public required IReadOnlyDictionary<string, string> Environment { get; init; }

    /// <summary>
    /// Gets the text written to standard input before it is closed, or <see langword="null" /> to leave it open.
    /// </summary>
    public string? Input { get; init; }

    /// <summary>
    /// Gets how long the process may run before it is killed, or <see langword="null" /> for no limit.
    /// </summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>
    /// Gets whether error output is mixed into the output.
    /// </summary>
    public bool MergeErrorOutput { get; init; }

    /// <summary>
    /// Gets whether the process survives the instance.
    /// </summary>
    public bool Detached { get; init; }

    /// <summary>
    /// Gets the most characters of each output that are kept: in all when the output is collected, and unread at one time when it is streamed, where it is also the longest a line may be.
    /// </summary>
    public long MaximumOutput { get; init; } = 16 * 1024 * 1024;

    /// <summary>
    /// Gets what is told, from any thread, that streamed output was dropped or cut; once for each time the reader falls behind.
    /// </summary>
    public Action<string>? Overflowed { get; init; }
}
