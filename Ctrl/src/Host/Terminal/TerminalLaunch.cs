namespace Markwardt.ControlScript;

/// <summary>
/// What to start behind a pseudo-terminal.
/// </summary>
internal sealed record TerminalLaunch
{
    /// <summary>
    /// Gets the program, resolved to a path or found through the search path of the child.
    /// </summary>
    public required string Program { get; init; }

    /// <summary>
    /// Gets the arguments of the program.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>
    /// Gets the directory the program starts in, or <see langword="null" /> for the directory of the runtime.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Gets the changes to the environment the child would inherit: a value sets a variable and <see langword="null" /> removes it.
    /// </summary>
    public IReadOnlyDictionary<string, string?> Environment { get; init; } = new Dictionary<string, string?>();

    /// <summary>
    /// Gets the initial number of columns.
    /// </summary>
    public int Columns { get; init; } = 80;

    /// <summary>
    /// Gets the initial number of rows.
    /// </summary>
    public int Rows { get; init; } = 24;
}
