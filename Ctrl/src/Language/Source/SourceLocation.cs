namespace Markwardt.ControlScript;

/// <summary>
/// A position in a source text. Lines and columns are 1-based and columns count Unicode scalar values.
/// </summary>
internal readonly record struct SourceLocation
{
    /// <summary>
    /// The 1-based line.
    /// </summary>
    public required int Line { get; init; }

    /// <summary>
    /// The 1-based column, counted in Unicode scalar values from the start of the line.
    /// </summary>
    public required int Column { get; init; }

    /// <summary>
    /// The 0-based UTF-16 offset into the source text.
    /// </summary>
    public required int Offset { get; init; }
}
