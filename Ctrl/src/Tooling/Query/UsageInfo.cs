namespace Markwardt.ControlScript;

/// <summary>
/// One place where a name is declared or used.
/// </summary>
internal sealed record UsageInfo
{
    /// <summary>
    /// Gets the file.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the line, from 1.
    /// </summary>
    public required int Line { get; init; }

    /// <summary>
    /// Gets the column, from 1, counted in Unicode scalar values.
    /// </summary>
    public required int Column { get; init; }

    /// <summary>
    /// Gets how the name is used.
    /// </summary>
    public required ReferenceKind Kind { get; init; }

    /// <summary>
    /// Gets the text of the line, trimmed.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets the span of the name.
    /// </summary>
    public required SourceSpan Span { get; init; }
}
