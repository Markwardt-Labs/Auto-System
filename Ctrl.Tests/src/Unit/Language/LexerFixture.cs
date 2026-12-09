namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Tokenizes text with the real lexer.
/// </summary>
internal sealed class LexerFixture
{
    private readonly ILexer lexer = new Lexer(new LayoutPass());

    /// <summary>
    /// Tokenizes text.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <param name="diagnostics">Receives the diagnostics.</param>
    /// <returns>The lex result.</returns>
    public LexResult Lex(string text, IDiagnosticCollector? diagnostics = null)
        => lexer.Tokenize(new("Test.ctrl", text), diagnostics ?? new DiagnosticCollector());

    /// <summary>
    /// Tokenizes text and describes the tokens as `Kind:Text` words, with layout tokens as `NL`, `INDENT`, `DEDENT` and `EOF`.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <returns>The description joined by spaces.</returns>
    public string Describe(string text)
        => string.Join(' ', Lex(text).Tokens.Select(Describe));

    /// <summary>
    /// Tokenizes text and returns the single token before the end of file token.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <returns>The token.</returns>
    public SyntaxToken Single(string text)
        => Assert.Single(Lex(text).Tokens, token => token.Kind != SyntaxTokenKind.EndOfFile);

    private string Describe(SyntaxToken token)
        => token.Kind switch
        {
            SyntaxTokenKind.NewLine => "NL",
            SyntaxTokenKind.Indent => "INDENT",
            SyntaxTokenKind.Dedent => "DEDENT",
            SyntaxTokenKind.EndOfFile => "EOF",
            _ => token.Text,
        };
}
