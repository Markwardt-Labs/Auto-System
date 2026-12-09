namespace Markwardt.ControlScript;

/// <summary>
/// One entity, function, test or named node subtree printed with its doc comment and nothing else.
/// </summary>
internal sealed record ShowResult
{
    /// <summary>
    /// Gets a value indicating whether the target was found.
    /// </summary>
    public required bool Found { get; init; }

    /// <summary>
    /// Gets the name that was asked for.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the file.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the kind of the target.
    /// </summary>
    public string? Kind { get; init; }

    /// <summary>
    /// Gets the first line, at the doc comment.
    /// </summary>
    public int StartLine { get; init; }

    /// <summary>
    /// Gets the last line.
    /// </summary>
    public int EndLine { get; init; }

    /// <summary>
    /// Gets the source text of the target, dedented so that it starts at column 1.
    /// </summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>
    /// Gets the lines that use the target, when usages were asked for.
    /// </summary>
    public IReadOnlyList<UsageInfo> Usages { get; init; } = [];

    /// <summary>
    /// Gets the names closest to the one that was not found.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; init; } = [];
}
