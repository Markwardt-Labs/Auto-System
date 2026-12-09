namespace Markwardt.ControlScript;

/// <summary>
/// Parses source text into a syntax tree. This is the entry point of the language front end.
/// </summary>
internal interface ISourceParser
{
    /// <summary>
    /// Parses a source text. Ordinary bad input never throws: the result carries the tree parsed so far and the diagnostics.
    /// </summary>
    /// <param name="source">The source text.</param>
    /// <param name="mode">What to parse the text as.</param>
    /// <returns>The tree and the diagnostics.</returns>
    ParseResult Parse(SourceText source, ParseMode mode);

    /// <summary>
    /// Creates source parsers.
    /// </summary>
    internal interface IFactory
    {
        /// <summary>
        /// Creates a source parser.
        /// </summary>
        /// <returns>The parser.</returns>
        ISourceParser Create();
    }

    /// <inheritdoc />
    internal sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public ISourceParser Create()
            => new SourceParser(new Lexer(new LayoutPass()), new Keywords());
    }
}

/// <inheritdoc />
internal sealed class SourceParser(ILexer lexer, IKeywords keywords) : ISourceParser
{
    /// <inheritdoc />
    public ParseResult Parse(SourceText source, ParseMode mode)
    {
        DiagnosticCollector lexical = new();
        LexResult lexed = lexer.Tokenize(source, lexical);
        DiagnosticCollector syntactic = new();
        SyntaxParser parser = new(lexed.Tokens, source, keywords);
        RootSyntax tree = parser.Parse(mode, syntactic);
        IEnumerable<Diagnostic> parsed = lexed.FailedAt is { } failedAt
            ? syntactic.Diagnostics.Where(diagnostic => diagnostic.Span.Start.Offset < failedAt)
            : syntactic.Diagnostics;
        return new()
        {
            Tree = tree,
            Diagnostics = [.. lexical.Diagnostics.Concat(parsed).OrderBy(diagnostic => diagnostic.Span.Start.Offset)],
        };
    }
}
