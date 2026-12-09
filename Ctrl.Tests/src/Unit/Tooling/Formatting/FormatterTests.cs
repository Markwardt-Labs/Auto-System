namespace Markwardt.ControlScript.Tests;

public sealed class FormatterTests
{
    public FormatterTests()
    {
        reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), walker);
        formatter = new Formatter(reader, new SyntaxComparer(), new DocBuilder(), new DocPrinter());
    }

    private readonly ISyntaxWalker walker = new SyntaxWalker();
    private readonly IFormatter formatter;
    private readonly ISourceReader reader;

    [Theory]
    [ClassData(typeof(FormatterCases))]
    public void Produces_the_canonical_text(string name, string input, string expected, bool succeeds)
    {
        FormatResult result = formatter.Format("/app/Main.ctrl", input);
        Assert.True(succeeds == result.Succeeded, name);
        Assert.Equal(expected, result.Text);
    }

    [Theory]
    [ClassData(typeof(FormatterCases))]
    public void Is_idempotent(string name, string input, string expected, bool succeeds)
    {
        _ = expected;
        _ = succeeds;
        FormatResult first = formatter.Format("/app/Main.ctrl", input);
        FormatResult second = formatter.Format("/app/Main.ctrl", first.Text);
        Assert.True(first.Text == second.Text, name);
        Assert.False(second.Changed, name);
    }

    [Theory]
    [ClassData(typeof(FormatterCases))]
    public void Preserves_the_meaning_and_the_comments(string name, string input, string expected, bool succeeds)
    {
        _ = expected;
        if (!succeeds)
        {
            return;
        }

        ParsedSource before = reader.Read("/app/Main.ctrl", input);
        ParsedSource after = reader.Read("/app/Main.ctrl", formatter.Format("/app/Main.ctrl", input).Text);
        Assert.False(after.HasErrors, name);
        Assert.True(before.Tree is null || new SyntaxComparer().AreEqual(before.Tree, after.Tree!), name);
        Assert.Equal(before.Comments.Select(comment => comment.Text.Trim()).Order(), after.Comments.Select(comment => comment.Text.Trim()).Order());
    }

    [Fact]
    public void A_file_with_syntax_errors_is_returned_unchanged_with_its_diagnostics()
    {
        FormatResult result = formatter.Format("/app/Main.ctrl", "function F(\n");
        Assert.False(result.Succeeded);
        Assert.False(result.Changed);
        Assert.Equal("function F(\n", result.Text);
        Assert.NotEmpty(result.Diagnostics);
    }

    [Fact]
    public void A_file_with_one_noncanonical_line_changes_only_that_line()
    {
        string input = "function A()\n  Print(1)\n\nfunction B()\n    Print(2)\n\nfunction C()\n  Print(3)\n";
        FormatResult result = formatter.Format("/app/Main.ctrl", input);
        string[] before = input.Split('\n');
        string[] after = result.Text.Split('\n');
        Assert.Equal(before.Length, after.Length);
        Assert.Equal([4], Enumerable.Range(0, before.Length).Where(index => before[index] != after[index]));
    }

    [Fact]
    public void Formatting_a_source_text_matches_formatting_by_path_and_text()
    {
        string input = "let a=1\n";
        Assert.Equal(formatter.Format("/app/Main.ctrl", input).Text, formatter.Format(new SourceText("/app/Main.ctrl", input)).Text);
    }

    [Fact]
    public void Lines_inside_multiline_strings_are_not_reindented()
    {
        string input = "let a = \"\"\"\n    keep   this\n  \"\"\"\n";
        FormatResult result = formatter.Format("/app/Main.ctrl", input);
        Assert.True(result.Succeeded);
        Assert.Contains("keep   this", result.Text);
    }

    [Fact]
    public void Lines_longer_than_the_limit_are_wrapped_only_where_a_line_can_wrap()
    {
        string text = "function F()\n  constant label = \"" + new string('x', 120) + "\"\n";
        FormatResult result = formatter.Format("/app/Main.ctrl", text);
        Assert.Equal(text, result.Text);
    }
}
