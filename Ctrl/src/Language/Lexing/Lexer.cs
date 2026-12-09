namespace Markwardt.ControlScript;

/// <summary>
/// Turns a source text into the token stream the parser reads, with indentation expressed as layout tokens.
/// </summary>
internal interface ILexer
{
    /// <summary>
    /// Tokenizes a source text. Ordinary bad input never throws: the first lexical error is reported and the tokens before it are returned.
    /// </summary>
    /// <param name="source">The source text.</param>
    /// <param name="diagnostics">Receives lexical and indentation errors.</param>
    /// <returns>The tokens, including newline, indent, dedent and end of file tokens.</returns>
    LexResult Tokenize(SourceText source, IDiagnosticCollector diagnostics);
}

/// <inheritdoc />
internal sealed class Lexer(ILayoutPass layout) : ILexer
{
    /// <inheritdoc />
    public LexResult Tokenize(SourceText source, IDiagnosticCollector diagnostics)
    {
        TokenScanner scanner = new(source);
        LexResult scanned = scanner.Scan(diagnostics);
        IReadOnlyList<SyntaxToken> tokens = scanned.FailedAt is { } failedAt
            ? [.. scanned.Tokens.Where(token => token.Span.Start.Offset < failedAt)]
            : scanned.Tokens;
        return layout.Apply(source, tokens, diagnostics, scanned.FailedAt);
    }
}
