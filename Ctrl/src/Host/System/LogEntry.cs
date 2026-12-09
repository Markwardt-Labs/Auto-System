namespace Markwardt.ControlScript;

/// <summary>
/// A structured log entry, the shape that <c>ctrl logs --json</c> prints.
/// </summary>
internal sealed record LogEntry
{
    /// <summary>
    /// Gets when the entry was written.
    /// </summary>
    public required DateTimeOffset Time { get; init; }

    /// <summary>
    /// Gets the monotonic sequence number the log sink gave the entry when it was written, which identifies the entry exactly (times have limited resolution); <c>0</c> for an entry not written yet.
    /// </summary>
    public long Sequence { get; init; }

    /// <summary>
    /// Gets the identifier of the instance that wrote it.
    /// </summary>
    public required string Instance { get; init; }

    /// <summary>
    /// Gets the member name of <c>LogLevel</c>.
    /// </summary>
    public required string Level { get; init; }

    /// <summary>
    /// Gets the message.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Gets the error kind of an error entry.
    /// </summary>
    public string? Kind { get; init; }

    /// <summary>
    /// Gets the file where an error was thrown.
    /// </summary>
    public string? File { get; init; }

    /// <summary>
    /// Gets the line where an error was thrown.
    /// </summary>
    public int? Line { get; init; }

    /// <summary>
    /// Gets the column where an error was thrown.
    /// </summary>
    public int? Column { get; init; }

    /// <summary>
    /// Gets the script stack of an error entry.
    /// </summary>
    public IReadOnlyList<string> StackTrace { get; init; } = [];

    /// <summary>
    /// Gets the data attached to the entry.
    /// </summary>
    public ScriptValue? Data { get; init; }
}
