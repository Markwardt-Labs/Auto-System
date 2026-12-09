namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Parses text with the real lexer and parser and describes the outcome.
/// </summary>
internal sealed class ParserFixture
{
    private readonly ISourceParser parser = new ISourceParser.Factory().Create();

    /// <summary>
    /// Parses text.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <param name="mode">The parse mode.</param>
    /// <returns>The parse result.</returns>
    public ParseResult Parse(string text, ParseMode mode = ParseMode.Module)
        => parser.Parse(new("Test.ctrl", text), mode);

    /// <summary>
    /// Parses a module and returns its statements, failing the test on any diagnostic.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <returns>The top level statements.</returns>
    public IReadOnlyList<StatementSyntax> ParseModule(string text)
    {
        ParseResult result = Parse(text);
        Assert.Empty(result.Diagnostics);
        return ((ModuleSyntax)result.Tree).Statements;
    }

    /// <summary>
    /// Parses statements and returns them, failing the test on any diagnostic.
    /// </summary>
    /// <param name="text">The source text.</param>
    /// <returns>The statements.</returns>
    public IReadOnlyList<StatementSyntax> ParseStatements(string text)
    {
        ParseResult result = Parse(text, ParseMode.Statements);
        Assert.Empty(result.Diagnostics);
        return ((ModuleSyntax)result.Tree).Statements;
    }

    /// <summary>
    /// Parses one expression and returns it, failing the test on any diagnostic.
    /// </summary>
    /// <param name="text">The expression text.</param>
    /// <returns>The expression.</returns>
    public ExpressionSyntax ParseExpression(string text)
        => Assert.IsAssignableFrom<ExpressionStatementSyntax>(Assert.Single(ParseStatements(text + "\n"))).Expression;

    /// <summary>
    /// Describes the first error of a result like the prototype did: code, position and message.
    /// </summary>
    /// <param name="result">The parse result.</param>
    /// <returns>The description, or null when there is no error.</returns>
    public string? DescribeFirstError(ParseResult result)
    {
        Diagnostic? first = result.Diagnostics.FirstOrDefault(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        return first is null ? null : $"{first.Code} {first.Span.Line}:{first.Span.Column}: {first.Message}";
    }
}
