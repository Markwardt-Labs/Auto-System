namespace Markwardt.ControlScript.Tests;

public sealed class CommentScannerTests
{
    private readonly ISourceReader reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker());

    private IReadOnlyList<SourceComment> Comments(string text)
        => reader.Read("/app/Main.ctrl", text).Comments;

    [Fact]
    public void Finds_a_line_comment_on_its_own_line()
    {
        SourceComment comment = Assert.Single(Comments("// note\nlet a = 1\n"));
        Assert.Equal(CommentKind.Line, comment.Kind);
        Assert.Equal("// note", comment.Text);
        Assert.False(comment.IsTrailing);
        Assert.Equal(1, comment.Line);
    }

    [Fact]
    public void Finds_a_trailing_comment_and_its_gap()
    {
        SourceComment comment = Assert.Single(Comments("let a = 1   // note\n"));
        Assert.True(comment.IsTrailing);
        Assert.Equal(3, comment.GapBefore);
    }

    [Fact]
    public void Tells_documentation_comments_from_line_comments()
    {
        IReadOnlyList<SourceComment> comments = Comments("/// doc\n// line\nlet a = 1\n");
        Assert.Equal(CommentKind.Documentation, comments[0].Kind);
        Assert.Equal(CommentKind.Line, comments[1].Kind);
    }

    [Fact]
    public void Block_comments_may_span_lines_and_nest()
    {
        SourceComment comment = Assert.Single(Comments("/* a /* b */\n c */\nlet a = 1\n"));
        Assert.Equal(CommentKind.Block, comment.Kind);
        Assert.Equal(1, comment.Line);
        Assert.Equal(2, comment.EndLine);
    }

    [Fact]
    public void A_double_slash_inside_a_string_is_not_a_comment()
        => Assert.Empty(Comments("let a = \"http://example.org\"\n"));

    [Fact]
    public void A_comment_inside_a_block_keeps_its_column()
    {
        SourceComment comment = Assert.Single(Comments("function F()\n  // inside\n  Print(1)\n"));
        Assert.Equal(2, comment.Column);
    }

    [Fact]
    public void A_file_without_comments_has_none()
        => Assert.Empty(Comments("let a = 1\n"));
}
