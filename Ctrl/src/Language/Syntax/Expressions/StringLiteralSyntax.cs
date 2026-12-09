namespace Markwardt.ControlScript;

/// <summary>
/// A string literal, plain, raw or multi-line, with its interpolations parsed.
/// </summary>
internal sealed record StringLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The text and interpolation parts in order, empty for an empty string.
    /// </summary>
    public required IReadOnlyList<StringPartSyntax> Parts { get; init; }

    /// <summary>
    /// True for a raw string.
    /// </summary>
    public bool IsRaw { get; init; }
}
