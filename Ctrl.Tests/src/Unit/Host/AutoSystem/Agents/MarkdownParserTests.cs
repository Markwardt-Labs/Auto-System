namespace Markwardt.ControlScript.Tests;

public sealed class MarkdownParserTests
{
    private readonly MarkdownParser parser = new();

    private JsonObject Block(string text, int index = 0)
        => (JsonObject)parser.Parse(text)[index]!;

    private string Kinds(JsonNode? inlines)
        => string.Join(",", inlines!.AsArray().Select(node => node!["kind"]!.GetValue<string>()));

    [Fact]
    public void AHeadingHasALevelAndInlines()
    {
        JsonObject block = Block("## Hello *world*");

        Assert.Equal("heading", block["kind"]!.GetValue<string>());
        Assert.Equal(2, block["level"]!.GetValue<int>());
        Assert.Equal("text,emphasis", Kinds(block["inlines"]));
    }

    [Fact]
    public void ALineOfHashesWithoutASpaceIsNotAHeading()
        => Assert.Equal("paragraph", Block("#tag")["kind"]!.GetValue<string>());

    [Fact]
    public void ConsecutiveLinesFormOneParagraphWithASoftBreakAsASpace()
    {
        JsonArray blocks = parser.Parse("one\ntwo\n\nthree");

        Assert.Equal(2, blocks.Count);
        Assert.Equal("one two", blocks[0]!["inlines"]![0]!["text"]!.GetValue<string>());
    }

    [Fact]
    public void TwoTrailingSpacesMakeAHardBreak()
        => Assert.Equal("text,break,text", Kinds(Block("one  \ntwo")["inlines"]));

    [Fact]
    public void StrongEmphasisStrikeAndCodeAreRecognized()
    {
        JsonObject block = Block("**a** _b_ ~~c~~ `d`");

        Assert.Equal("strong,text,emphasis,text,strike,text,code", Kinds(block["inlines"]));
        Assert.Equal("d", block["inlines"]![6]!["text"]!.GetValue<string>());
    }

    [Fact]
    public void ASnakeCaseWordIsNotEmphasis()
        => Assert.Equal("text", Kinds(Block("some_snake_case_word")["inlines"]));

    [Fact]
    public void AStarListInsideCodeIsLeftAlone()
    {
        JsonObject block = Block("`a*b` and c*d");

        Assert.Equal("code,text", Kinds(block["inlines"]));
    }

    [Fact]
    public void ALinkHasAUrlAndChildren()
    {
        JsonObject link = (JsonObject)Block("see [the **docs**](https://example.com/a_(b))")["inlines"]![1]!;

        Assert.Equal("link", link["kind"]!.GetValue<string>());
        Assert.Equal("https://example.com/a_(b)", link["url"]!.GetValue<string>());
        Assert.Equal("text,strong", Kinds(link["children"]));
    }

    [Fact]
    public void ABareAddressBecomesALinkWithoutItsTrailingPunctuation()
    {
        JsonObject link = (JsonObject)Block("go to https://example.com/x.")["inlines"]![1]!;

        Assert.Equal("https://example.com/x", link["url"]!.GetValue<string>());
    }

    [Fact]
    public void AnImageKeepsItsAltTextAndUrl()
    {
        JsonObject image = (JsonObject)Block("![alt text](pic.png)")["inlines"]![0]!;

        Assert.Equal("image", image["kind"]!.GetValue<string>());
        Assert.Equal("alt text", image["text"]!.GetValue<string>());
        Assert.Equal("pic.png", image["url"]!.GetValue<string>());
    }

    [Fact]
    public void AFencedBlockKeepsItsLanguageAndLines()
    {
        JsonObject block = Block("```bash\necho hi\n\nls\n```\nafter");

        Assert.Equal("code", block["kind"]!.GetValue<string>());
        Assert.Equal("bash", block["language"]!.GetValue<string>());
        Assert.Equal("echo hi\n\nls", block["text"]!.GetValue<string>());
        Assert.Equal("paragraph", Block("```bash\necho hi\n```\nafter", 1)["kind"]!.GetValue<string>());
    }

    [Fact]
    public void AnUnclosedFenceRunsToTheEnd()
        => Assert.Equal("a\nb", Block("```\na\nb")["text"]!.GetValue<string>());

    [Fact]
    public void BulletListsHaveItemsAndNestedLists()
    {
        JsonObject list = Block("- one\n- two\n  - nested\n- three");

        Assert.Equal("list", list["kind"]!.GetValue<string>());
        Assert.False(list["ordered"]!.GetValue<bool>());
        JsonArray items = list["items"]!.AsArray();
        Assert.Equal(3, items.Count);
        Assert.Equal("paragraph,list", string.Join(",", items[1]!.AsArray().Select(node => node!["kind"]!.GetValue<string>())));
    }

    [Fact]
    public void AnOrderedListRemembersItsStart()
    {
        JsonObject list = Block("3. a\n4. b");

        Assert.True(list["ordered"]!.GetValue<bool>());
        Assert.Equal(3, list["start"]!.GetValue<int>());
        Assert.Equal(2, list["items"]!.AsArray().Count);
    }

    [Fact]
    public void ADifferentMarkerStartsANewList()
        => Assert.Equal(2, parser.Parse("- a\n1. b").Count);

    [Fact]
    public void AListItemContinuesOnAnIndentedLine()
    {
        JsonObject list = Block("- first\n  second\n- third");

        Assert.Equal("first second", list["items"]![0]![0]!["inlines"]![0]!["text"]!.GetValue<string>());
    }

    [Fact]
    public void AQuoteHoldsBlocks()
    {
        JsonObject quote = Block("> # Title\n> body\n> - item");

        Assert.Equal("quote", quote["kind"]!.GetValue<string>());
        Assert.Equal("heading,paragraph,list", string.Join(",", quote["blocks"]!.AsArray().Select(node => node!["kind"]!.GetValue<string>())));
    }

    [Fact]
    public void ARuleIsNotAList()
        => Assert.Equal("rule", Block("---")["kind"]!.GetValue<string>());

    [Fact]
    public void ATableHasAHeaderAlignmentsAndPaddedRows()
    {
        JsonObject table = Block("| a | b |\n|:--|--:|\n| 1 | **2** |\n| 3 |\n\nafter");

        Assert.Equal("table", table["kind"]!.GetValue<string>());
        Assert.Equal(2, table["header"]!.AsArray().Count);
        Assert.Equal("left", table["alignments"]![0]!.GetValue<string>());
        Assert.Equal("right", table["alignments"]![1]!.GetValue<string>());
        Assert.Equal(2, table["rows"]!.AsArray().Count);
        Assert.Equal("strong", table["rows"]![0]![1]![0]!["kind"]!.GetValue<string>());
        Assert.Empty(table["rows"]![1]![1]!.AsArray());
    }

    [Fact]
    public void AnEscapedMarkerIsPlainText()
        => Assert.Equal("*not*", Block("\\*not\\*")["inlines"]![0]!["text"]!.GetValue<string>());

    [Fact]
    public void WindowsLineEndingsAndEmptyTextAreHandled()
    {
        Assert.Equal(2, parser.Parse("a\r\n\r\nb").Count);
        Assert.Empty(parser.Parse(string.Empty));
    }
}
