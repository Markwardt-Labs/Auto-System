namespace Markwardt.ControlScript;

/// <summary>
/// A comment found in a source text. The lexer treats comments as whitespace, so tooling recovers them from the gaps between tokens.
/// </summary>
internal sealed record SourceComment
{
    /// <summary>
    /// Gets the offset of the first character.
    /// </summary>
    public required int Start { get; init; }

    /// <summary>
    /// Gets the offset after the last character.
    /// </summary>
    public required int End { get; init; }

    /// <summary>
    /// Gets the comment text including its delimiters.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets the kind of comment.
    /// </summary>
    public required CommentKind Kind { get; init; }

    /// <summary>
    /// Gets the 1-based line the comment starts on.
    /// </summary>
    public required int Line { get; init; }

    /// <summary>
    /// Gets the 1-based line the comment ends on.
    /// </summary>
    public required int EndLine { get; init; }

    /// <summary>
    /// Gets the number of columns of whitespace before the comment on its first line, or the column of the code before it when it trails code.
    /// </summary>
    public required int Column { get; init; }

    /// <summary>
    /// Gets a value indicating whether code precedes the comment on its first line.
    /// </summary>
    public required bool IsTrailing { get; init; }

    /// <summary>
    /// Gets the number of spaces between the code and the comment when the comment trails code.
    /// </summary>
    public int GapBefore { get; init; }
}
