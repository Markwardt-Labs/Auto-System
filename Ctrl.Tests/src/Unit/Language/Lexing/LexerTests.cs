namespace Markwardt.ControlScript.Tests;

public sealed class LexerTests
{
    [Fact]
    public void LayoutReceivesTheRawTokensAndTheErrorOffset()
    {
        Mock<ILayoutPass> layout = new();
        LexResult canned = new() { Tokens = [], FailedAt = 4 };
        layout
            .Setup(pass => pass.Apply(It.IsAny<SourceText>(), It.IsAny<IReadOnlyList<SyntaxToken>>(), It.IsAny<IDiagnosticCollector>(), It.IsAny<int?>()))
            .Returns(canned);
        DiagnosticCollector diagnostics = new();

        LexResult result = new Lexer(layout.Object).Tokenize(new("Test.ctrl", "a = ;\n"), diagnostics);

        Assert.Same(canned, result);
        Assert.Equal("E0101", Assert.Single(diagnostics.Diagnostics).Code);
        layout.Verify(pass => pass.Apply(
            It.IsAny<SourceText>(),
            It.Is<IReadOnlyList<SyntaxToken>>(tokens => tokens.Select(token => token.Text).SequenceEqual(new[] { "a", "=" })),
            diagnostics,
            4));
    }

    [Fact]
    public void LayoutReceivesAllTokensWhenScanningSucceeds()
    {
        Mock<ILayoutPass> layout = new();
        layout
            .Setup(pass => pass.Apply(It.IsAny<SourceText>(), It.IsAny<IReadOnlyList<SyntaxToken>>(), It.IsAny<IDiagnosticCollector>(), It.IsAny<int?>()))
            .Returns(new LexResult { Tokens = [] });

        new Lexer(layout.Object).Tokenize(new("Test.ctrl", "a = 1\n"), new DiagnosticCollector());

        layout.Verify(pass => pass.Apply(
            It.IsAny<SourceText>(),
            It.Is<IReadOnlyList<SyntaxToken>>(tokens => tokens.Count == 3),
            It.IsAny<IDiagnosticCollector>(),
            null));
    }

    [Fact]
    public void EndOfFileTokenIsLocatedAtTheEndOfTheText()
    {
        LexResult result = new LexerFixture().Lex("a = 1\n");

        SyntaxToken end = result.Tokens[^1];
        Assert.Equal(SyntaxTokenKind.EndOfFile, end.Kind);
        Assert.Equal(6, end.Span.Start.Offset);
    }
}
