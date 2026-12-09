namespace Markwardt.ControlScript;

/// <summary>
/// A range of a source file from a start location up to, and excluding, an end location.
/// </summary>
internal readonly record struct SourceSpan
{
    /// <summary>
    /// The path of the file the range lies in.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// The first location of the range.
    /// </summary>
    public required SourceLocation Start { get; init; }

    /// <summary>
    /// The location after the last character of the range.
    /// </summary>
    public required SourceLocation End { get; init; }

    /// <summary>
    /// Gets the 1-based line of the start.
    /// </summary>
    public int Line => Start.Line;

    /// <summary>
    /// Gets the 1-based column of the start.
    /// </summary>
    public int Column => Start.Column;

    /// <summary>
    /// Gets the 1-based line of the end.
    /// </summary>
    public int EndLine => End.Line;

    /// <summary>
    /// Gets the 1-based column of the end.
    /// </summary>
    public int EndColumn => End.Column;

    /// <summary>
    /// Gets the number of UTF-16 characters in the range.
    /// </summary>
    public int Length => End.Offset - Start.Offset;

    /// <summary>
    /// Creates the range covering this range and another one.
    /// </summary>
    /// <param name="other">The other range.</param>
    /// <returns>The range from the earlier start to the later end.</returns>
    public SourceSpan Through(SourceSpan other)
        => this with
        {
            Start = other.Start.Offset < Start.Offset ? other.Start : Start,
            End = other.End.Offset > End.Offset ? other.End : End,
        };

    /// <inheritdoc />
    public override string ToString()
        => $"{File}:{Line}:{Column}";
}
