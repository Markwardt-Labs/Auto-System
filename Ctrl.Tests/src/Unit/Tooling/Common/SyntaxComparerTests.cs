namespace Markwardt.ControlScript.Tests;

public sealed class SyntaxComparerTests
{
    private readonly ISyntaxComparer comparer = new SyntaxComparer();
    private readonly ISourceReader reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker());

    private ModuleSyntax Parse(string text)
        => reader.Read("/app/Main.ctrl", text).Tree!;

    [Fact]
    public void Texts_that_differ_only_in_layout_are_equal()
        => Assert.True(comparer.AreEqual(Parse("let a=1+2\n"), Parse("let a = 1 + 2\n\n\n")));

    [Fact]
    public void Spans_and_inline_forms_do_not_count()
        => Assert.True(comparer.AreEqual(Parse("function F() => 1\n"), Parse("function F()\n  1\n")));

    [Fact]
    public void Different_names_are_different()
    {
        ModuleSyntax first = Parse("let a = 1\n");
        ModuleSyntax second = Parse("let b = 1\n");
        Assert.False(comparer.AreEqual(first, second));
        Assert.Contains("'a' versus 'b'", comparer.FirstDifference(first, second));
    }

    [Fact]
    public void Different_literals_are_different()
        => Assert.False(comparer.AreEqual(Parse("let a = 1\n"), Parse("let a = 2\n")));

    [Fact]
    public void Different_statement_counts_are_different()
        => Assert.Contains("2 items versus 1", comparer.FirstDifference(Parse("let a = 1\nlet b = 2\n"), Parse("let a = 1\n")));

    [Fact]
    public void Different_node_kinds_are_different()
        => Assert.False(comparer.AreEqual(Parse("let a = 1\n"), Parse("let a = \"x\"\n")));

    [Fact]
    public void Equal_trees_have_no_difference()
        => Assert.Null(comparer.FirstDifference(Parse("let a = 1\n"), Parse("let a = 1\n")));

    [Fact]
    public void Comments_are_not_part_of_the_syntax()
        => Assert.True(comparer.AreEqual(Parse("// note\nlet a = 1\n"), Parse("let a = 1 // other\n")));
}
