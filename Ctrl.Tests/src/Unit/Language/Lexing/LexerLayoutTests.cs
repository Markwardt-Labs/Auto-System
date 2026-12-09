namespace Markwardt.ControlScript.Tests;

public sealed class LexerLayoutTests
{
    private readonly LexerFixture fixture = new();

    [Theory]
    [InlineData("a\nb\n", "a NL b EOF")]
    [InlineData("if a\n  b\n  c\nd\n", "if a NL INDENT b NL c DEDENT d EOF")]
    [InlineData("if a\n  if b\n    c\nd\n", "if a NL INDENT if b NL INDENT c DEDENT DEDENT d EOF")]
    [InlineData("if a\n  b", "if a NL INDENT b DEDENT EOF")]
    [InlineData("a\n\n\n// comment\n  // indented comment\nb\n", "a NL b EOF")]
    public void LayoutInsertsNewlineIndentAndDedentTokens(string text, string expected)
        => Assert.Equal(expected, fixture.Describe(text));

    [Theory]
    [InlineData("x = foo(a,\n  b)\ny\n", "x = foo ( a , b ) NL y EOF")]
    [InlineData("x = foo(a\n  b)\n", "x = foo ( a NL b ) EOF")]
    [InlineData("x = foo(\n  a\n  b\n)\n", "x = foo ( a NL b ) EOF")]
    [InlineData("x = (a\n  + b)\n", "x = ( a NL + b ) EOF")]
    [InlineData("x = a +\n  b\n", "x = a + b EOF")]
    [InlineData("x = a ==\n  b\n", "x = a == b EOF")]
    [InlineData("x = a >\n  b\n", "x = a > NL INDENT b DEDENT EOF")]
    [InlineData("x = a >=\n  b\n", "x = a >= NL INDENT b DEDENT EOF")]
    [InlineData("x = a\n  .b\n    .c\n", "x = a . b . c EOF")]
    [InlineData("x = a\n  ?.b\n", "x = a ?. b EOF")]
    [InlineData("x = a\n|> f\n", "x = a |> f EOF")]
    [InlineData("x = a\n  && b\n  || c\n  ?? d\n", "x = a && b || c ?? d EOF")]
    [InlineData("x = a is\n  b\n", "x = a is b EOF")]
    [InlineData("x = f(\n  a =>\n    a)\n", "x = f ( a => a ) EOF")]
    [InlineData("a:\n  b\n", "a : b EOF")]
    [InlineData("x = a\n// comment\n  .b\n", "x = a . b EOF")]
    public void ContinuationRulesJoinLines(string text, string expected)
        => Assert.Equal(expected, fixture.Describe(text));

    [Fact]
    public void IndentationOfALineAfterABlockCommentStartsAtTheCommentLine()
    {
        SyntaxToken token = fixture.Lex("/* a\n   b */ x = 1\n").Tokens.First(candidate => candidate.Text == "x");

        Assert.Equal(0, token.LineIndent);
        Assert.True(token.IsFirstOnLine);
    }

    [Fact]
    public void ShebangAndByteOrderMarkAreIgnored()
    {
        LexResult result = fixture.Lex("\uFEFF#!/usr/bin/env ctrl\nx = 1\n");

        Assert.Equal("x = 1 EOF", fixture.Describe("\uFEFF#!/usr/bin/env ctrl\nx = 1\n"));
        Assert.Equal(2, result.Tokens[0].Span.Line);
        Assert.Null(result.FailedAt);
    }

    [Fact]
    public void CrLfLineEndingsAreAccepted()
        => Assert.Equal("a NL b EOF", fixture.Describe("a\r\nb\r\n"));

    [Fact]
    public void BareCarriageReturnIsReported()
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex("a\rb\n", diagnostics);

        Assert.Equal(Diagnostic.InvalidLiteral, Assert.Single(diagnostics.Diagnostics).Code);
    }

    [Fact]
    public void TabInIndentationIsReportedWithAFix()
    {
        DiagnosticCollector diagnostics = new();

        LexResult result = fixture.Lex("if a\n\tb\n", diagnostics);

        Diagnostic diagnostic = Assert.Single(diagnostics.Diagnostics);
        Assert.Equal("E0102", diagnostic.Code);
        Assert.Equal(2, diagnostic.Span.Line);
        Assert.Equal("  ", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
        Assert.NotNull(result.FailedAt);
    }

    [Fact]
    public void TabInsideALineIsWhitespace()
        => Assert.Equal("a = 1 EOF", fixture.Describe("a\t=\t1\n"));

    [Theory]
    [InlineData("a;\n", "E0101")]
    [InlineData("a = {}\n", "E0101")]
    [InlineData("  a\n", "E0103")]
    [InlineData("if a\n    b\n  c\n", "E0104")]
    public void LayoutAndBraceErrorsHaveTheirCodes(string text, string code)
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex(text, diagnostics);

        Assert.Equal(code, Assert.Single(diagnostics.Diagnostics).Code);
    }

    [Fact]
    public void SemicolonErrorOffersToDeleteIt()
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex("a;\n", diagnostics);

        TextEdit edit = Assert.Single(Assert.Single(Assert.Single(diagnostics.Diagnostics).Fixes).Edits);
        Assert.Equal("", edit.NewText);
        Assert.Equal(2, edit.Span.Column);
    }

    [Fact]
    public void TokensBeforeAnErrorAreKeptAndBlocksAreClosed()
    {
        DiagnosticCollector diagnostics = new();

        LexResult result = fixture.Lex("if a\n  b\n  c;\n", diagnostics);

        Assert.Equal(12, result.FailedAt);
        Assert.Equal(SyntaxTokenKind.EndOfFile, result.Tokens[^1].Kind);
        Assert.Equal(SyntaxTokenKind.Dedent, result.Tokens[^2].Kind);
    }

    [Theory]
    [InlineData("x = (a\n", "unclosed '('")]
    [InlineData("x = a)\n", "unmatched ')'")]
    [InlineData("x = (a]\n", "does not match")]
    public void UnbalancedBracketsAreReported(string text, string message)
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex(text, diagnostics);

        Diagnostic diagnostic = Assert.Single(diagnostics.Diagnostics);
        Assert.Equal(Diagnostic.UnmatchedBracket, diagnostic.Code);
        Assert.Contains(message, diagnostic.Message);
    }

    [Theory]
    [InlineData("a /// doc\n", null)]
    [InlineData("/// first\n/// second\nfunction", "first\nsecond")]
    [InlineData("// plain\nfunction", null)]
    [InlineData("///no space\nfunction", "no space")]
    public void DocumentationCommentsAttachToTheNextToken(string text, string? expected)
        => Assert.Equal(expected, fixture.Lex(text).Tokens.Last(token => token.Kind == SyntaxTokenKind.Name).Documentation);

    [Fact]
    public void NestedBlockCommentsAreSkipped()
        => Assert.Equal("x = 1 EOF", fixture.Describe("/* a /* nested */ b */ x = 1\n"));

    [Fact]
    public void UnterminatedBlockCommentIsReported()
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex("x = 1 /* open\n", diagnostics);

        Assert.Contains("unterminated block comment", Assert.Single(diagnostics.Diagnostics).Message);
    }
}
