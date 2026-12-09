namespace Markwardt.ControlScript.Tests;

public sealed class NodeTreeTests
{
    private readonly ParserFixture fixture = new();

    private IReadOnlyList<NodeItemSyntax> Nodes(string text)
    {
        ParseResult result = fixture.Parse(text, ParseMode.Nodes);
        Assert.Empty(result.Diagnostics);
        return Assert.IsType<NodeListSyntax>(result.Tree).Items;
    }

    [Fact]
    public void NodeLineArgumentFormsAreRecorded()
    {
        IReadOnlyList<NodeItemSyntax> items = Nodes("Text \"Hi\"\nText todo.Description\nCard(\"Title\", subtitle: \"x\")\nSeparator\n");

        NodeElementSyntax literal = Assert.IsType<NodeElementSyntax>(items[0]);
        NodeElementSyntax path = Assert.IsType<NodeElementSyntax>(items[1]);
        NodeElementSyntax call = Assert.IsType<NodeElementSyntax>(items[2]);
        NodeElementSyntax none = Assert.IsType<NodeElementSyntax>(items[3]);
        Assert.Equal(ArgumentForm.Literal, literal.Form);
        Assert.IsType<StringLiteralSyntax>(Assert.Single(literal.Arguments).Value);
        Assert.Equal(ArgumentForm.Path, path.Form);
        Assert.Equal("Description", Assert.IsType<MemberExpressionSyntax>(Assert.Single(path.Arguments).Value).Name);
        Assert.Equal(ArgumentForm.Call, call.Form);
        Assert.Equal("subtitle", call.Arguments[1].Name);
        Assert.Equal(ArgumentForm.None, none.Form);
    }

    [Fact]
    public void PartLikeNamesInANodeBodyAreNodesWithProperties()
    {
        NodeElementSyntax node = Assert.IsType<NodeElementSyntax>(Assert.Single(Nodes(
            "Switch \"x\"\n  Track\n    Background: #000\n    Height: 4\n  Thumb\n    Background: #fff\n    Hover\n      Opacity: 1\n")));

        NodeElementSyntax track = Assert.IsType<NodeElementSyntax>(node.Items[0]);
        NodeElementSyntax thumb = Assert.IsType<NodeElementSyntax>(node.Items[1]);
        Assert.Equal(("Track", ArgumentForm.None), (track.Name, track.Form));
        Assert.Equal(["Background", "Height"], track.Items.Cast<PropertyItemSyntax>().Select(property => property.Name));
        Assert.Equal("Thumb", thumb.Name);
        Assert.IsType<PropertyItemSyntax>(thumb.Items[0]);
        Assert.Equal(VisualState.Hover, Assert.IsType<StateBlockSyntax>(thumb.Items[1]).State);
    }

    [Fact]
    public void DefaultEventIsAStatementAndABodyMayFollow()
    {
        NodeElementSyntax button = Assert.IsType<NodeElementSyntax>(Assert.Single(Nodes("Button \"Add\" => Add()\n  Variant: .Primary\n")));

        Assert.IsType<ExpressionStatementSyntax>(button.DefaultEvent);
        PropertyItemSyntax property = Assert.IsType<PropertyItemSyntax>(Assert.Single(button.Items));
        Assert.IsType<EnumerationShorthandSyntax>(property.Value);
    }

    [Fact]
    public void BodyHoldsEveryItemKind()
    {
        NodeElementSyntax node = Assert.IsType<NodeElementSyntax>(Assert.Single(Nodes(
            "Input\n  Value <=> query\n  Placeholder: \"Search\"\n  on Change(event) => Go(event)\n  shortcut Key.S with ModifierKey.Control => Save()\n  Hover\n    Opacity: 0.9\n  Selected: true\n  let local = 1\n  derive twice = local * 2\n  Text \"child\"\n")));

        Assert.Equal("Value", Assert.IsType<TwoWayBindingSyntax>(node.Items[0]).Name);
        Assert.IsType<PropertyItemSyntax>(node.Items[1]);
        Assert.IsType<HandlerSyntax>(Assert.IsType<NodeStatementSyntax>(node.Items[2]).Statement);
        ShortcutSyntax shortcut = Assert.IsType<ShortcutSyntax>(node.Items[3]);
        Assert.NotNull(shortcut.Modifiers);
        Assert.Equal(VisualState.Hover, Assert.IsType<StateBlockSyntax>(node.Items[4]).State);
        Assert.Equal("Selected", Assert.IsType<PropertyItemSyntax>(node.Items[5]).Name);
        Assert.IsType<VariableDeclarationSyntax>(Assert.IsType<NodeStatementSyntax>(node.Items[6]).Statement);
        Assert.IsType<DeriveDeclarationSyntax>(Assert.IsType<NodeStatementSyntax>(node.Items[7]).Statement);
        Assert.IsType<NodeElementSyntax>(node.Items[8]);
    }

    [Fact]
    public void ControlFlowNodesHoldBlocks()
    {
        IReadOnlyList<NodeItemSyntax> items = Nodes("if loading\n  Text \"Loading\"\nelse if failed\n  Text \"Failed\"\nelse\n  Text \"Done\"\nfor todo in todos key todo.Identifier\n  TodoRow(todo)\nmatch mode\n  ViewMode.List => ListPage()\n  ViewMode.Grid =>\n    GridPage()\n      Columns: 3\n");

        NodeIfSyntax branch = Assert.IsType<NodeIfSyntax>(items[0]);
        Assert.Equal(2, branch.Branches.Count);
        Assert.NotNull(branch.ElseBlock);
        NodeForSyntax loop = Assert.IsType<NodeForSyntax>(items[1]);
        Assert.NotNull(loop.Key);
        NodeMatchSyntax match = Assert.IsType<NodeMatchSyntax>(items[2]);
        Assert.Equal("ListPage", Assert.IsType<NodeElementSyntax>(Assert.Single(match.Arms[0].Block.Items)).Name);
        NodeElementSyntax grid = Assert.IsType<NodeElementSyntax>(Assert.Single(match.Arms[1].Block.Items));
        Assert.Single(grid.Items);
    }

    [Fact]
    public void TemplatesHaveParametersAndNodes()
    {
        NodeElementSyntax list = Assert.IsType<NodeElementSyntax>(Assert.Single(Nodes("ListView\n  item(file, index)\n    Text(file)\n  cell(row)\n    Text(row)\n")));

        TemplateSyntax item = Assert.IsType<TemplateSyntax>(list.Items[0]);
        TemplateSyntax cell = Assert.IsType<TemplateSyntax>(list.Items[1]);
        Assert.Equal(TemplateKind.Item, item.Kind);
        Assert.Equal(2, item.Parameters.Count);
        Assert.Equal(TemplateKind.Cell, cell.Kind);
        Assert.Single(item.Block.Items);
    }

    [Fact]
    public void CallShapedLineInANodeBodyIsANode()
        => Assert.Equal("Refresh", Assert.IsType<NodeElementSyntax>(Assert.Single(Nodes("Refresh()\n"))).Name);

    [Fact]
    public void LocalFunctionAndEffectAreWrapped()
    {
        IReadOnlyList<NodeItemSyntax> items = Nodes("function Go() => 1\neffect => Log()\n");

        Assert.IsType<FunctionDeclarationSyntax>(Assert.IsType<NodeStatementSyntax>(items[0]).Statement);
        Assert.IsType<EffectSyntax>(Assert.IsType<NodeStatementSyntax>(items[1]).Statement);
    }

    [Fact]
    public void ArrowAtTheEndOfANodeLineIsAnError()
    {
        ParseResult result = fixture.Parse("Button \"Add\" =>\n  Add()\n", ParseMode.Nodes);

        Assert.Contains("expected a statement", Assert.Single(result.Diagnostics).Message);
    }

    [Fact]
    public void NodeSpansCoverTheirBody()
    {
        NodeElementSyntax node = Assert.IsType<NodeElementSyntax>(Assert.Single(Nodes("Column\n  Text \"a\"\n  Text \"b\"\n")));

        Assert.Equal((1, 1, 3, 11), (node.Span.Line, node.Span.Column, node.Span.EndLine, node.Span.EndColumn));
    }
}
