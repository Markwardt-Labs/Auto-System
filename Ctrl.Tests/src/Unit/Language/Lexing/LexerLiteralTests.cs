namespace Markwardt.ControlScript.Tests;

public sealed class LexerLiteralTests
{
    private readonly LexerFixture fixture = new();

    [Theory]
    [InlineData("42", "Integer")]
    [InlineData("1_000", "Integer")]
    [InlineData("0xFF", "Integer")]
    [InlineData("0b1010_1010", "Integer")]
    [InlineData("3.14", "Float")]
    [InlineData("1e3", "Float")]
    [InlineData("2.5e-3", "Float")]
    [InlineData("250Milliseconds", "Duration")]
    [InlineData("1.5Seconds", "Duration")]
    [InlineData("1Hour", "Duration")]
    [InlineData("3Days", "Duration")]
    [InlineData("50%", "Percent")]
    [InlineData("#fff", "Color")]
    [InlineData("#3b82f680", "Color")]
    [InlineData("\"text\"", "String")]
    [InlineData("r\"C:\\path\\{x}\"", "RawString")]
    [InlineData("`git log`", "Command")]
    public void LiteralsHaveTheirKind(string text, string kind)
    {
        SyntaxToken token = fixture.Single(text);

        Assert.Equal(Enum.Parse<SyntaxTokenKind>(kind), token.Kind);
        Assert.Equal(text, token.Text);
    }

    [Fact]
    public void NumberFollowedByRangeIsAnInteger()
        => Assert.Equal("1 .. 10 EOF", fixture.Describe("1..10"));

    [Fact]
    public void NumberFollowedByInclusiveRangeIsAnInteger()
        => Assert.Equal("1 ..= 10 EOF", fixture.Describe("1..=10"));

    [Fact]
    public void RemainderNeedsSpaceAroundThePercentSign()
    {
        Assert.Equal("10 % 3 EOF", fixture.Describe("10 % 3"));
        Assert.Equal(SyntaxTokenKind.Percent, fixture.Lex("10%3").Tokens[0].Kind);
    }

    [Theory]
    [InlineData("3Weeks", "unknown duration unit")]
    [InlineData("0x", "hex literal needs digits")]
    [InlineData("0b", "binary literal needs digits")]
    [InlineData("0xFFg", "unexpected characters")]
    [InlineData("#ff", "invalid color")]
    [InlineData("#ggg", "invalid color")]
    public void InvalidNumbersAndColorsAreReported(string text, string message)
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex(text, diagnostics);

        Diagnostic diagnostic = Assert.Single(diagnostics.Diagnostics);
        Assert.Equal(Diagnostic.InvalidLiteral, diagnostic.Code);
        Assert.Contains(message, diagnostic.Message);
    }

    [Theory]
    [InlineData("\"a\\nb\"", "a\nb")]
    [InlineData("\"tab\\there\"", "tab\there")]
    [InlineData("\"q\\\"q\"", "q\"q")]
    [InlineData("\"\\{ \\}\"", "{ }")]
    [InlineData("\"\\\\\"", "\\")]
    [InlineData("\"\\0\"", "\0")]
    [InlineData("\"smile \\u{1F600}\"", "smile \U0001F600")]
    [InlineData("\"\"", "")]
    public void StringEscapesAreDecoded(string text, string expected)
    {
        SyntaxToken token = fixture.Single(text);

        string actual = string.Concat(token.Parts.OfType<TextTokenPart>().Select(part => part.Text));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("\"\\q\"", "unknown escape")]
    [InlineData("\"a}\"", "literal '}'")]
    [InlineData("\"abc", "unterminated string")]
    [InlineData("\"{a\"", "unterminated")]
    [InlineData("\"\\u{zz}\"", "invalid")]
    [InlineData("\"{ // c\n}\"", "comment")]
    [InlineData("`a \\n`", "unknown escape")]
    public void InvalidStringsAreReported(string text, string message)
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex(text, diagnostics);

        Assert.Contains(message, Assert.Single(diagnostics.Diagnostics).Message);
    }

    [Fact]
    public void InterpolationHoldsTheTokensOfItsExpression()
    {
        SyntaxToken token = fixture.Single("\"Hello {name}, {a + b}!\"");

        Assert.Collection(
            token.Parts,
            part => Assert.Equal("Hello ", Assert.IsType<TextTokenPart>(part).Text),
            part => Assert.Equal(["name", "}"], Assert.IsType<InterpolationTokenPart>(part).Tokens.Select(inner => inner.Text)),
            part => Assert.Equal(", ", Assert.IsType<TextTokenPart>(part).Text),
            part => Assert.Equal(["a", "+", "b", "}"], Assert.IsType<InterpolationTokenPart>(part).Tokens.Select(inner => inner.Text)),
            part => Assert.Equal("!", Assert.IsType<TextTokenPart>(part).Text));
    }

    [Fact]
    public void InterpolationMayContainNestedStrings()
    {
        SyntaxToken token = fixture.Single("\"{name ?? \"Unknown\"} and {f(\"{x}\")}\"");

        Assert.Equal(3, token.Parts.Count);
        InterpolationTokenPart first = Assert.IsType<InterpolationTokenPart>(token.Parts[0]);
        Assert.Equal(SyntaxTokenKind.String, first.Tokens[2].Kind);
    }

    [Fact]
    public void RawStringsKeepBackslashesAndBraces()
    {
        SyntaxToken token = fixture.Single("r\"C:\\path\\{x}\"");

        Assert.Equal("C:\\path\\{x}", Assert.IsType<TextTokenPart>(Assert.Single(token.Parts)).Text);
    }

    [Fact]
    public void RawStringsCannotContainAQuote()
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex("r\"a\"b\"\n", diagnostics);

        Assert.Single(diagnostics.Diagnostics);
    }

    [Fact]
    public void MultilineStringDropsTheOpeningNewlineAndTheClosingIndentation()
    {
        SyntaxToken token = fixture.Single("\"\"\"\n    first\n      second\n\n    third\n    \"\"\"");

        Assert.Equal("first\n  second\n\nthird", Assert.IsType<TextTokenPart>(Assert.Single(token.Parts)).Text);
    }

    [Fact]
    public void MultilineStringAppliesEscapesAndInterpolation()
    {
        SyntaxToken token = fixture.Single("\"\"\"\n  a\\tb {x}\n  c\n  \"\"\"");

        Assert.Collection(
            token.Parts,
            part => Assert.Equal("a\tb ", Assert.IsType<TextTokenPart>(part).Text),
            part => Assert.IsType<InterpolationTokenPart>(part),
            part => Assert.Equal("\nc", Assert.IsType<TextTokenPart>(part).Text));
    }

    [Fact]
    public void RawMultilineStringIsNotInterpolated()
    {
        SyntaxToken token = fixture.Single("r\"\"\"\n  a\\b {c}\n  \"\"\"");

        Assert.Equal(SyntaxTokenKind.RawString, token.Kind);
        Assert.Equal("a\\b {c}", Assert.IsType<TextTokenPart>(Assert.Single(token.Parts)).Text);
    }

    [Fact]
    public void MultilineStringLinesDoNotTakePartInBlockIndentation()
        => Assert.Equal("x = \"\"\"\n  a\n    b\n  \"\"\" NL y EOF", fixture.Describe("x = \"\"\"\n  a\n    b\n  \"\"\"\ny\n"));

    [Theory]
    [InlineData("\"\"\"a\"\"\"", "opening line")]
    [InlineData("\"\"\"\n  a\"\"\"", "first non-blank")]
    [InlineData("\"\"\"\n a\n  \"\"\"", "indented less")]
    [InlineData("\"\"\"\n  a\n", "unterminated")]
    public void InvalidMultilineStringsAreReported(string text, string message)
    {
        DiagnosticCollector diagnostics = new();

        fixture.Lex(text, diagnostics);

        Assert.Contains(message, Assert.Single(diagnostics.Diagnostics).Message);
    }

    [Fact]
    public void CommandLiteralHasRawInterpolation()
    {
        SyntaxToken token = fixture.Single("`git log -n {count} {!flags}`");

        Assert.Collection(
            token.Parts,
            part => Assert.Equal("git log -n ", Assert.IsType<TextTokenPart>(part).Text),
            part => Assert.False(Assert.IsType<InterpolationTokenPart>(part).IsRaw),
            part => Assert.Equal(" ", Assert.IsType<TextTokenPart>(part).Text),
            part => Assert.True(Assert.IsType<InterpolationTokenPart>(part).IsRaw));
    }

    [Fact]
    public void CommandLiteralEscapesAreBacktickBackslashAndBraces()
    {
        SyntaxToken token = fixture.Single("`a \\` \\\\ \\{ \\}`");

        Assert.Equal("a ` \\ { }", Assert.IsType<TextTokenPart>(Assert.Single(token.Parts)).Text);
    }

    [Theory]
    [InlineData("...", "...")]
    [InlineData("<=>", "<=>")]
    [InlineData("**=", "**=")]
    [InlineData("??=", "??=")]
    [InlineData("?.", "?.")]
    [InlineData("->", "->")]
    [InlineData("|>", "|>")]
    public void LongestOperatorWins(string text, string expected)
        => Assert.Equal(expected, fixture.Single(text).Text);

    [Fact]
    public void UnderscoreAndShorthandDotAreOrdinaryTokens()
        => Assert.Equal("_ . Center EOF", fixture.Describe("_ .Center"));

    [Fact]
    public void ColumnsCountUnicodeScalarValues()
    {
        LexResult result = fixture.Lex("x = \"\U0001F600\" + y\n");

        SyntaxToken y = result.Tokens.First(token => token.Text == "y");
        Assert.Equal(1, y.Span.Line);
        Assert.Equal(11, y.Span.Column);
        Assert.Equal(y.Span.Column + 1, y.Span.EndColumn);
    }

    [Fact]
    public void MultilineTokenSpansEndOnTheLastLine()
    {
        SyntaxToken token = fixture.Lex("x = \"\"\"\n  a\n  \"\"\"\n").Tokens.First(candidate => candidate.Kind == SyntaxTokenKind.String);

        Assert.Equal(1, token.Span.Line);
        Assert.Equal(3, token.Span.EndLine);
        Assert.Equal(6, token.Span.EndColumn);
    }
}
