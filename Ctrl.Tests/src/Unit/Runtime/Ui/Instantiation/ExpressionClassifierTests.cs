namespace Markwardt.ControlScript.Tests;

public sealed class ExpressionClassifierTests
{
    private readonly ExpressionClassifier classifier = new();
    private readonly ISourceParser parser = new ISourceParser.Factory().Create();

    private ExpressionSyntax Expression(string text)
    {
        ParseResult result = parser.Parse(new SourceText("/x.ctrl", $"state probe = {text}\n"), ParseMode.Module);
        StateDeclarationSyntax state = ((ModuleSyntax)result.Tree).Statements.OfType<StateDeclarationSyntax>().First();
        return state.Value;
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2.5")]
    [InlineData("\"text\"")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("#ff0000")]
    [InlineData("150Milliseconds")]
    [InlineData("50%")]
    [InlineData("[1, 2, 3]")]
    [InlineData("[[1, 2], [3, 4]]")]
    [InlineData("(5)")]
    [InlineData("-1")]
    [InlineData("!true")]
    public void LiteralsAreConstants(string text)
        => Assert.True(classifier.IsConstant(Expression(text)));

    [Theory]
    [InlineData("count")]
    [InlineData("count + 1")]
    [InlineData("\"n {count}\"")]
    [InlineData("[count]")]
    [InlineData("Theme.Accent")]
    [InlineData("Compute(1)")]
    [InlineData("if flag then 1 else 2")]
    [InlineData("1 + 2")]
    [InlineData("todo.Done")]
    public void ExpressionsThatMayReadStateAreNotConstants(string text)
        => Assert.False(classifier.IsConstant(Expression(text)));
}
