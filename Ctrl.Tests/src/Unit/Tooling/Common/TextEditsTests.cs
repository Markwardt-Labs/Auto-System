namespace Markwardt.ControlScript.Tests;

public sealed class TextEditsTests
{
    private readonly ITextEdits edits = new TextEdits();

    private TextEdit Edit(string text, int start, int end, string replacement)
        => new() { Span = new SourceText("/app/Main.ctrl", text).GetSpan(start, end), NewText = replacement };

    [Fact]
    public void Applies_one_replacement()
        => Assert.Equal("let value = 1", edits.Apply("let name = 1", [Edit("let name = 1", 4, 8, "value")]));

    [Fact]
    public void Applies_several_edits_regardless_of_their_order()
    {
        string text = "abc def ghi";
        Assert.Equal("ABC def GHI", edits.Apply(text, [Edit(text, 8, 11, "GHI"), Edit(text, 0, 3, "ABC")]));
    }

    [Fact]
    public void Applies_an_insertion()
        => Assert.Equal("ab-cd", edits.Apply("abcd", [Edit("abcd", 2, 2, "-")]));

    [Fact]
    public void Applies_a_deletion()
        => Assert.Equal("ad", edits.Apply("abcd", [Edit("abcd", 1, 3, string.Empty)]));

    [Fact]
    public void Applies_nothing_when_there_are_no_edits()
        => Assert.Equal("abcd", edits.Apply("abcd", []));

    [Fact]
    public void Adjacent_edits_do_not_overlap()
        => Assert.Equal("xy", edits.Apply("ab", [Edit("ab", 0, 1, "x"), Edit("ab", 1, 2, "y")]));

    [Fact]
    public void Overlapping_edits_are_refused_and_nothing_is_applied()
    {
        string text = "abcdef";
        TextEditException failure = Assert.Throws<TextEditException>(() => edits.Apply(text, [Edit(text, 0, 4, "x"), Edit(text, 3, 5, "y")]));
        Assert.Contains("overlap", failure.Message);
    }

    [Fact]
    public void Two_insertions_at_one_point_have_no_defined_order()
    {
        string text = "abc";
        Assert.NotNull(edits.Validate(text.Length, [Edit(text, 1, 1, "x"), Edit(text, 1, 1, "y")]));
    }

    [Fact]
    public void An_edit_outside_the_text_is_refused()
    {
        TextEdit outside = new() { Span = new SourceText("/app/Main.ctrl", "abcdefgh").GetSpan(6, 8), NewText = "x" };
        Assert.NotNull(edits.Validate(4, [outside]));
        Assert.Throws<TextEditException>(() => edits.Apply("abcd", [outside]));
    }

    [Fact]
    public void Valid_edits_have_no_problem()
        => Assert.Null(edits.Validate(4, [Edit("abcd", 0, 1, "x"), Edit("abcd", 2, 3, "y")]));

    [Fact]
    public void Duplicate_edits_are_removed_before_applying()
    {
        string text = "abc";
        IReadOnlyList<TextEdit> distinct = edits.Distinct([Edit(text, 0, 1, "x"), Edit(text, 0, 1, "x"), Edit(text, 2, 3, "z")]);
        Assert.Equal(2, distinct.Count);
        Assert.Equal("xbz", edits.Apply(text, distinct));
    }

    [Fact]
    public void Edits_with_the_same_span_and_different_text_are_both_kept()
    {
        string text = "abc";
        Assert.Equal(2, edits.Distinct([Edit(text, 0, 1, "x"), Edit(text, 0, 1, "y")]).Count);
    }

    [Fact]
    public void Identical_texts_have_an_empty_diff()
        => Assert.Equal(string.Empty, edits.Diff("/app/Main.ctrl", "a\nb\n", "a\nb\n"));

    [Fact]
    public void A_changed_line_shows_as_a_removal_and_an_addition_with_context()
    {
        string diff = edits.Diff("/app/Main.ctrl", "one\ntwo\nthree\n", "one\nTWO\nthree\n");
        Assert.StartsWith("--- /app/Main.ctrl\n+++ /app/Main.ctrl\n@@ -1,4 +1,4 @@\n", diff);
        Assert.Contains("\n-two\n+TWO\n", diff);
        Assert.Contains("\n one\n", diff);
    }

    [Fact]
    public void An_added_line_shows_only_as_an_addition()
    {
        string diff = edits.Diff("/app/Main.ctrl", "a\nc\n", "a\nb\nc\n");
        Assert.Contains("\n+b\n", diff);
        Assert.DoesNotContain("\n-", diff.Split("+++")[1]);
    }

    [Fact]
    public void A_removed_line_shows_only_as_a_removal()
    {
        string diff = edits.Diff("/app/Main.ctrl", "a\nb\nc\n", "a\nc\n");
        Assert.Contains("\n-b\n", diff);
    }

    [Fact]
    public void Far_apart_changes_produce_separate_hunks()
    {
        string before = string.Join('\n', Enumerable.Range(1, 30).Select(number => $"line {number}")) + "\n";
        string after = before.Replace("line 2\n", "changed 2\n", StringComparison.Ordinal).Replace("line 28\n", "changed 28\n", StringComparison.Ordinal);
        string diff = edits.Diff("/app/Main.ctrl", before, after);
        Assert.Equal(2, diff.Split('\n').Count(line => line.StartsWith("@@", StringComparison.Ordinal)));
    }
}
