namespace Markwardt.ControlScript.Tests;

public sealed class SyntaxWalkerTests
{
    private readonly ISyntaxWalker walker = new SyntaxWalker();
    private readonly ISourceReader reader = new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker());

    [Fact]
    public void Children_of_a_binary_expression_are_its_operands()
    {
        ModuleSyntax tree = reader.Read("/app/Main.ctrl", "let a = 1 + 2\n").Tree!;
        VariableDeclarationSyntax declaration = Assert.IsType<VariableDeclarationSyntax>(tree.Statements[0]);
        BinaryExpressionSyntax sum = Assert.IsType<BinaryExpressionSyntax>(declaration.Value);
        IReadOnlyList<SyntaxNode> children = walker.Children(sum);
        Assert.Equal(2, children.Count);
        Assert.All(children, child => Assert.IsType<IntegerLiteralSyntax>(child));
    }

    [Fact]
    public void Descendants_include_the_node_and_everything_below_it_in_source_order()
    {
        ModuleSyntax tree = reader.Read("/app/Main.ctrl", "function F(a)\n  a + 1\n").Tree!;
        List<string> names = [.. walker.Descendants(tree).Select(node => node.GetType().Name)];
        Assert.Equal("ModuleSyntax", names[0]);
        Assert.Contains("ParameterSyntax", names);
        Assert.True(names.IndexOf("ParameterSyntax") < names.IndexOf("BinaryExpressionSyntax"));
    }

    [Fact]
    public void A_leaf_has_no_children()
    {
        ModuleSyntax tree = reader.Read("/app/Main.ctrl", "let a = 1\n").Tree!;
        VariableDeclarationSyntax declaration = Assert.IsType<VariableDeclarationSyntax>(tree.Statements[0]);
        Assert.Empty(walker.Children(declaration.Value));
    }

    [Fact]
    public void Descendants_of_a_node_tree_include_nested_items()
    {
        ModuleSyntax tree = reader.Read("/app/Main.ctrl", "window Main\n  Column\n    Text \"a\"\n").Tree!;
        Assert.Equal(2, walker.Descendants(tree).OfType<NodeElementSyntax>().Count());
    }
}
