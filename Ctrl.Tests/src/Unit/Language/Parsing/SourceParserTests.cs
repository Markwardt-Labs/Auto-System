namespace Markwardt.ControlScript.Tests;

public sealed class SourceParserTests
{
    private readonly LexerFixture lexing = new();

    [Fact]
    public void LexicalErrorsComeFirstAndLaterSyntaxErrorsAreSuppressed()
    {
        SourceText source = new("Test.ctrl", "a = 1\nb = = 2\n");
        Diagnostic lexical = new()
        {
            Code = Diagnostic.InvalidLiteral,
            Message = "lexical problem",
            Span = source.GetSpan(6, 7),
        };
        Mock<ILexer> lexer = new();
        lexer
            .Setup(candidate => candidate.Tokenize(source, It.IsAny<IDiagnosticCollector>()))
            .Callback<SourceText, IDiagnosticCollector>((_, collector) => collector.Add(lexical))
            .Returns(new LexResult { Tokens = lexing.Lex(source.Text).Tokens, FailedAt = 6 });

        ParseResult result = new SourceParser(lexer.Object, new Keywords()).Parse(source, ParseMode.Module);

        Assert.Same(lexical, Assert.Single(result.Diagnostics));
        Assert.Single(((ModuleSyntax)result.Tree).Statements);
    }

    [Fact]
    public void SyntaxErrorsBeforeTheLexicalErrorAreKept()
    {
        SourceText source = new("Test.ctrl", "a = = 1\nb = 2\n");
        Mock<ILexer> lexer = new();
        lexer
            .Setup(candidate => candidate.Tokenize(source, It.IsAny<IDiagnosticCollector>()))
            .Callback<SourceText, IDiagnosticCollector>((_, collector) => collector.Add(new()
            {
                Code = Diagnostic.InvalidLiteral,
                Message = "lexical problem",
                Span = source.GetSpan(8, 9),
            }))
            .Returns(new LexResult { Tokens = lexing.Lex(source.Text).Tokens, FailedAt = 8 });

        ParseResult result = new SourceParser(lexer.Object, new Keywords()).Parse(source, ParseMode.Module);

        Assert.Equal(["E0100", "E0105"], result.Diagnostics.Select(diagnostic => diagnostic.Code));
    }

    [Fact]
    public void KeywordsDecideWhatIsAName()
    {
        Mock<IKeywords> keywords = new();
        keywords.Setup(candidate => candidate.IsReserved("answer")).Returns(true);
        SourceText source = new("Test.ctrl", "x = answer\n");

        ParseResult result = new SourceParser(new Lexer(new LayoutPass()), keywords.Object).Parse(source, ParseMode.Statements);

        Assert.Contains("keyword 'answer'", Assert.Single(result.Diagnostics).Message);
        keywords.Verify(candidate => candidate.IsReserved("answer"), Times.AtLeastOnce);
    }

    [Fact]
    public void FactoryCreatesAWorkingParser()
    {
        ISourceParser parser = new ISourceParser.Factory().Create();

        ParseResult result = parser.Parse(new("Test.ctrl", "x = 1\n"), ParseMode.Statements);

        Assert.False(result.HasErrors);
        Assert.IsType<ModuleSyntax>(result.Tree);
    }

    [Fact]
    public void NodesModeReturnsANodeList()
    {
        ISourceParser parser = new ISourceParser.Factory().Create();

        ParseResult result = parser.Parse(new("Test.ctrl", "Text \"a\"\nText \"b\"\n"), ParseMode.Nodes);

        Assert.Equal(2, Assert.IsType<NodeListSyntax>(result.Tree).Items.Count);
    }

    [Fact]
    public void EmptyTextParsesToAnEmptyTree()
    {
        ISourceParser parser = new ISourceParser.Factory().Create();

        ParseResult result = parser.Parse(new("Test.ctrl", ""), ParseMode.Module);

        Assert.Empty(result.Diagnostics);
        Assert.Empty(((ModuleSyntax)result.Tree).Statements);
    }

    [Fact]
    public void DiagnosticCollectorReportsErrors()
    {
        DiagnosticCollector collector = new();
        SourceText source = new("Test.ctrl", "x");

        collector.Add(new() { Code = "W0101", Severity = DiagnosticSeverity.Warning, Message = "warn", Span = source.GetSpan(0, 1) });
        Assert.False(collector.HasErrors);

        collector.Add(new() { Code = "E0100", Message = "error", Span = source.GetSpan(0, 1) });
        Assert.True(collector.HasErrors);
        Assert.Equal(2, collector.Diagnostics.Count);
    }

    [Fact]
    public void DiagnosticTextNamesTheLocationAndCode()
    {
        SourceText source = new("File.ctrl", "ab\ncd");

        Diagnostic diagnostic = new() { Code = "E0100", Message = "oops", Span = source.GetSpan(3, 4) };

        Assert.Equal("File.ctrl:2:1: error E0100: oops", diagnostic.ToString());
    }

    [Theory]
    [InlineData("let", true)]
    [InlineData("on", true)]
    [InlineData("Window", false)]
    [InlineData("key", false)]
    public void KeywordsKnowTheReservedWords(string word, bool reserved)
        => Assert.Equal(reserved, new Keywords().IsReserved(word));

    [Theory]
    [InlineData("Hover", true)]
    [InlineData("Selected", true)]
    [InlineData("Active", false)]
    public void KeywordsKnowTheStateBlockNames(string word, bool isStateBlock)
        => Assert.Equal(isStateBlock, new Keywords().IsStateBlockName(word));
}
