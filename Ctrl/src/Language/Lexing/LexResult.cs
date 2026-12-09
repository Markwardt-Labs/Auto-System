namespace Markwardt.ControlScript;

/// <summary>
/// The tokens of a source text.
/// </summary>
internal sealed record LexResult
{
    /// <summary>
    /// The tokens, ending with an end of file token once layout was applied.
    /// </summary>
    public required IReadOnlyList<SyntaxToken> Tokens { get; init; }

    /// <summary>
    /// The offset of the first lexical error, or null when the whole text was lexed. The tokens end before that offset.
    /// </summary>
    public int? FailedAt { get; init; }
}
