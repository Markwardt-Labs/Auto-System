namespace Markwardt.ControlScript;

/// <summary>
/// An interpolated `{...}` of a string token, held as the tokens of its expression.
/// </summary>
internal sealed record InterpolationTokenPart : StringTokenPart
{
    /// <summary>
    /// The tokens of the expression followed by an end of file token located at the closing brace.
    /// </summary>
    public required IReadOnlyList<SyntaxToken> Tokens { get; init; }

    /// <summary>
    /// True for `{!expression}` in a command literal.
    /// </summary>
    public bool IsRaw { get; init; }

    /// <summary>
    /// The location of the opening brace.
    /// </summary>
    public required SourceSpan Span { get; init; }
}
