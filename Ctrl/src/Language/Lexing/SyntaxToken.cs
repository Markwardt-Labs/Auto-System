namespace Markwardt.ControlScript;

/// <summary>
/// A token produced by the lexer, with the layout facts the parser needs.
/// </summary>
internal sealed record SyntaxToken
{
    /// <summary>
    /// The kind of token.
    /// </summary>
    public required SyntaxTokenKind Kind { get; init; }

    /// <summary>
    /// The source text of the token; the kind name for layout tokens.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// The range of the token. Layout tokens have an empty range.
    /// </summary>
    public required SourceSpan Span { get; init; }

    /// <summary>
    /// True when the token is the first token of its physical line.
    /// </summary>
    public bool IsFirstOnLine { get; init; }

    /// <summary>
    /// The number of leading spaces of the line, set on the first token of a line.
    /// </summary>
    public int LineIndent { get; init; }

    /// <summary>
    /// The number of brackets open before the token.
    /// </summary>
    public int BracketDepth { get; init; }

    /// <summary>
    /// True when whitespace, a comment or a line start directly precedes the token.
    /// </summary>
    public bool HasSpaceBefore { get; init; }

    /// <summary>
    /// The decoded parts of a string or command token.
    /// </summary>
    public IReadOnlyList<StringTokenPart> Parts { get; init; } = [];

    /// <summary>
    /// The doc comment lines that directly precede the token, joined by newlines.
    /// </summary>
    public string? Documentation { get; init; }

    /// <summary>
    /// Tells whether the token is the given operator or punctuation.
    /// </summary>
    /// <param name="text">The operator text.</param>
    /// <returns>True when the token is that operator.</returns>
    public bool IsOperator(string text)
        => Kind == SyntaxTokenKind.Operator && Text == text;

    /// <summary>
    /// Tells whether the token is the given name or keyword.
    /// </summary>
    /// <param name="text">The name text.</param>
    /// <returns>True when the token is that name.</returns>
    public bool IsName(string text)
        => Kind == SyntaxTokenKind.Name && Text == text;

    /// <inheritdoc />
    public override string ToString()
        => $"{Kind}({Text})@{Span.Line}:{Span.Column}";
}
