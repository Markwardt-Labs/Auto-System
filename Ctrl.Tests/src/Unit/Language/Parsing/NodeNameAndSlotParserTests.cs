namespace Markwardt.ControlScript.Tests;

public sealed class NodeNameAndSlotParserTests
{
    private readonly ParserFixture fixture = new();

    [Theory]
    [InlineData("Kit.Card\n", "Kit.Card", "None", 0)]
    [InlineData("Kit.Card(\"Disks\", subtitle: \"x\")\n", "Kit.Card", "Call", 2)]
    [InlineData("Kit.Card item.Name\n", "Kit.Card", "Path", 1)]
    [InlineData("Kit.Card \"x\"\n", "Kit.Card", "Literal", 1)]
    [InlineData("Kit.Cards.Card label\n", "Kit.Cards.Card", "Path", 1)]
    [InlineData("Text todo.Description\n", "Text", "Path", 1)]
    public void ParsesQualifiedNodeNames(string source, string name, string form, int arguments)
    {
        NodeElementSyntax element = Assert.IsType<NodeElementSyntax>(Assert.Single(ParseNodes(source)));

        Assert.Equal(name, element.Name);
        Assert.Equal(form, element.Form.ToString());
        Assert.Equal(arguments, element.Arguments.Count);
    }

    [Fact]
    public void KeepsANamePathArgumentApartFromTheName()
    {
        NodeElementSyntax element = Assert.IsType<NodeElementSyntax>(Assert.Single(ParseNodes("Kit.Card item.Name\n")));
        MemberExpressionSyntax path = Assert.IsType<MemberExpressionSyntax>(Assert.Single(element.Arguments).Value);

        Assert.Equal("Name", path.Name);
        Assert.Equal("item", Assert.IsType<NameExpressionSyntax>(path.Target).Name);
    }

    [Fact]
    public void ParsesAQualifiedNodeWithADefaultEventAndABody()
    {
        NodeElementSyntax element = Assert.IsType<NodeElementSyntax>(Assert.Single(ParseNodes("Kit.Button \"Go\" => Go()\n  Width: 1\n  Kit.Icon\n")));

        Assert.NotNull(element.DefaultEvent);
        Assert.Equal(2, element.Items.Count);
        Assert.Equal("Kit.Icon", Assert.IsType<NodeElementSyntax>(element.Items[1]).Name);
    }

    [Fact]
    public void ParsesQualifiedNodesInMatchArms()
    {
        NodeMatchSyntax match = Assert.IsType<NodeMatchSyntax>(Assert.Single(ParseNodes("match mode\n  Mode.A => Kit.List(items)\n  Mode.B => Kit.Grid items.All\n  _ =>\n    Kit.Page\n      Width: 1\n")));

        Assert.Equal(["Kit.List", "Kit.Grid", "Kit.Page"], match.Arms.Select(arm => Assert.IsType<NodeElementSyntax>(Assert.Single(arm.Block.Items)).Name));
    }

    [Theory]
    [InlineData("Kit.\n", "directly after '.'")]
    [InlineData("Kit. Card\n", "directly after '.'")]
    [InlineData("Kit.if\n", "directly after '.'")]
    [InlineData("Kit .Card\n", "expected end of line but found '.' after the node name 'Kit'")]
    public void RejectsMalformedQualifiedNodeNames(string source, string message)
        => AssertError(source, message, "dots of a qualified");

    [Theory]
    [InlineData("slot\n", null)]
    [InlineData("slot Header\n", "Header")]
    public void ParsesSlotPlaceholders(string source, string? name)
    {
        SlotSyntax slot = Assert.IsType<SlotSyntax>(Assert.Single(ParseNodes(source)));

        Assert.Equal(name, slot.Name);
        Assert.Empty(slot.Items);
    }

    [Theory]
    [InlineData("slot Actions\n  Button \"Add\" => Add()\n  slot\n", "Actions")]
    [InlineData("slot\n  Button \"Add\" => Add()\n  slot\n", null)]
    public void ParsesSlotFillings(string source, string? name)
    {
        SlotSyntax slot = Assert.IsType<SlotSyntax>(Assert.Single(ParseNodes(source)));

        Assert.Equal(name, slot.Name);
        Assert.Equal(2, slot.Items.Count);
        Assert.IsType<SlotSyntax>(slot.Items[1]);
        Assert.Equal(3, slot.Span.EndLine);
    }

    [Fact]
    public void ParsesSlotsAmongOtherItemsOfAUsage()
    {
        NodeElementSyntax usage = Assert.IsType<NodeElementSyntax>(Assert.Single(ParseNodes("Page(\"Contacts\")\n  slot Actions\n    Button \"Add\"\n  Text \"Main\"\n  slot Footer\n")));

        Assert.Equal(["Actions", "Text", "Footer"], usage.Items.Select(item => item switch
        {
            SlotSyntax slot => slot.Name,
            NodeElementSyntax element => element.Name,
            _ => null,
        }));
    }

    [Theory]
    [InlineData("slot: 1\n", typeof(PropertyItemSyntax))]
    [InlineData("slot <=> x\n", typeof(TwoWayBindingSyntax))]
    public void KeepsPropertiesCalledSlot(string source, Type expected)
        => Assert.IsType(expected, Assert.Single(ParseNodes(source)));

    [Theory]
    [InlineData("slot \"Header\"\n", "expected end of line after 'slot'", "written bare")]
    [InlineData("slot(Header)\n", "expected end of line after 'slot'", "written bare")]
    [InlineData("slot Header Footer\n", "expected end of line after 'slot Header'", "alone on its line")]
    [InlineData("slot Header => Close()\n", "expected end of line after 'slot Header'", "indented block below")]
    [InlineData("slot Kit.Header\n", "expected end of line after 'slot Kit'", "single name")]
    [InlineData("slot if\n", "expected end of line after 'slot'", null)]
    [InlineData("match x\n  Mode.A => slot\n", "cannot be written on the line of a match arm", "indented block")]
    [InlineData("match x\n  Mode.A => slot Header\n", "cannot be written on the line of a match arm", "indented block")]
    public void RejectsMalformedSlots(string source, string message, string? hint)
        => AssertError(source, message, hint);

    [Theory]
    [InlineData("slot Header\n  Button \"x\"\n")]
    [InlineData("function F()\n  slot Header\n    Button \"x\"\n")]
    public void ExplainsThatASlotBlockBelongsInANodeBody(string source)
    {
        Diagnostic first = fixture.Parse(source).Diagnostics[0];

        Assert.Contains("'slot Header' is only allowed inside a node body", first.Message, StringComparison.Ordinal);
        Assert.Contains("component usage", first.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public void KeepsSlotAsAnOrdinaryNameInStatements()
        => Assert.Equal(3, fixture.ParseStatements("slot = 1\nslot.Use()\nslot\n").Count);

    private IReadOnlyList<NodeItemSyntax> ParseNodes(string source)
    {
        ParseResult result = fixture.Parse(source, ParseMode.Nodes);
        Assert.Empty(result.Diagnostics);
        return ((NodeListSyntax)result.Tree).Items;
    }

    private void AssertError(string source, string message, string? hint)
    {
        Diagnostic first = fixture.Parse(source, ParseMode.Nodes).Diagnostics[0];

        Assert.Contains(message, first.Message, StringComparison.Ordinal);
        if (hint is not null)
        {
            Assert.Contains(hint, first.Hint, StringComparison.Ordinal);
        }
    }
}
