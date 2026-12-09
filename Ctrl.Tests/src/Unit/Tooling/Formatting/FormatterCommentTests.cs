namespace Markwardt.ControlScript.Tests;

public sealed class FormatterCommentTests
{
    private readonly IFormatter formatter = new Formatter(new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker()), new SyntaxComparer(), new DocBuilder(), new DocPrinter());

    [Theory]
    [InlineData("function F()\n  Print(\"a\", // note\n    \"b\")\n\nfunction G() => 1\n")]
    [InlineData("function F(values)\n  if values.Contains(1, // first\n      2)\n    Print(1)\n  Print(2)\n")]
    [InlineData("window W\n  Text(Label(1, /* one */\n    2))\n  Text \"after\"\n")]
    [InlineData("style A extends B\n  // nothing of its own yet\n\nconstant x = 1\n")]
    [InlineData("component P\n  Column\n    style Big extends Base\n      // later\n    Text \"x\"\n")]
    public void ACommentIsKeptOnceAndInItsPlace(string source)
    {
        FormatResult result = formatter.Format("/app/Main.ctrl", source);

        Assert.True(result.Succeeded, string.Join('\n', result.Diagnostics));
        Assert.Equal(source, result.Text);
    }
}
