namespace Markwardt.ControlScript;

/// <summary>
/// A replacement of a range of source text.
/// </summary>
internal sealed record TextEdit
{
    /// <summary>
    /// The range to replace.
    /// </summary>
    public required SourceSpan Span { get; init; }

    /// <summary>
    /// The replacement text, empty to delete the range.
    /// </summary>
    public required string NewText { get; init; }
}
