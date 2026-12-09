namespace Markwardt.ControlScript.Tests;

public sealed class ImportAndStyleParserTests
{
    private readonly ParserFixture fixture = new();

    [Fact]
    public void ParsesAStyleRequest()
    {
        ImportSyntax import = Assert.IsType<ImportSyntax>(Assert.Single(fixture.ParseModule("import styles from \"Library/Theme\"\n")));

        Assert.True(import.IsStyleRequest);
        Assert.Equal("Library/Theme", import.Path);
        Assert.Null(import.Alias);
        Assert.Empty(import.Names);
    }

    [Theory]
    [InlineData("import styles as palette from \"Colors\"\n", "styles:palette")]
    [InlineData("import styles, Card from \"Colors\"\n", "styles:,Card:")]
    [InlineData("import Card, styles from \"Colors\"\n", "Card:,styles:")]
    public void ParsesANameCalledStylesAsAnOrdinaryImport(string source, string expected)
    {
        ImportSyntax import = Assert.IsType<ImportSyntax>(Assert.Single(fixture.ParseModule(source)));

        Assert.False(import.IsStyleRequest);
        Assert.Equal(expected, string.Join(',', import.Names.Select(name => $"{name.Name}:{name.Alias}")));
    }

    [Theory]
    [InlineData("import \"styles\"\n")]
    [InlineData("import \"Theme\" as styles\n")]
    public void DoesNotTreatOtherImportsAsStyleRequests(string source)
        => Assert.False(Assert.IsType<ImportSyntax>(Assert.Single(fixture.ParseModule(source))).IsStyleRequest);

    [Theory]
    [InlineData("import styles \"Theme\"\n", "expected 'from'", "import styles from")]
    [InlineData("import styles from \"Theme\" as Kit\n", "a style request imports no names", "second import")]
    [InlineData("import styles from Theme\n", "expected an import path string", null)]
    [InlineData("import styles from \"{x}\"\n", "string literals", null)]
    public void RejectsMalformedStyleRequests(string source, string message, string? hint)
        => AssertError(source, message, hint);

    [Fact]
    public void ParsesAStyleWithBasesAndABody()
    {
        StyleSyntax style = ParseStyle("style Primary for Button extends Rounded, Kit.Wide\n  Color: #fff\n");

        Assert.Equal("Primary", style.Name);
        Assert.Equal("Button", style.ForWidget);
        Assert.Equal(["Rounded", "Kit.Wide"], style.Extends.Select(item => item.Name));
        Assert.Single(style.Items);
    }

    [Fact]
    public void SpansABaseNameExactly()
    {
        StyleSyntax style = ParseStyle("style Pill extends Rounded, Kit.Wide\n");

        Assert.Equal([(1, 20, 27), (1, 29, 37)], style.Extends.Select(item => (item.Span.Line, item.Span.Column, item.Span.Column + item.Span.End.Offset - item.Span.Start.Offset)));
    }

    [Theory]
    [InlineData("style Pill extends Rounded\n")]
    [InlineData("private style Pill extends Rounded\n")]
    [InlineData("style for Button extends Rounded\n")]
    [InlineData("style for Kit.Card extends Kit.Base\n")]
    [InlineData("style Pill extends Rounded,\n  Wide\n")]
    public void NeedsNoBodyWithBases(string source)
    {
        StyleSyntax style = ParseStyle(source);

        Assert.NotEmpty(style.Extends);
        Assert.Empty(style.Items);
    }

    [Fact]
    public void ContinuesWithTheNextItemAfterABodilessStyle()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule("style A extends B\nstyle C extends A\n\nlet x = 1\n");

        Assert.Equal(3, statements.Count);
    }

    [Theory]
    [InlineData("style for Kit.Card\n  Color: #fff\n", null)]
    [InlineData("style Wide for Kit.Cards.Card\n  Color: #fff\n", "Wide")]
    public void ParsesAQualifiedForTarget(string source, string? name)
    {
        StyleSyntax style = ParseStyle(source);

        Assert.Equal(name, style.Name);
        Assert.StartsWith("Kit.Card", style.ForWidget, StringComparison.Ordinal);
    }

    [Fact]
    public void ParsesBodilessStylesInThemesAndNodeBodies()
    {
        ThemeSyntax theme = Assert.IsType<ThemeSyntax>(Assert.Single(fixture.ParseModule("theme T extends Kit.Ocean\n  style for Button extends Rounded\n  Accent: #fff\n")));
        WindowSyntax window = Assert.IsType<WindowSyntax>(Assert.Single(fixture.ParseModule("window W\n  style for Kit.Card extends Rounded\n  Column\n")));

        Assert.Equal("Kit.Ocean", theme.Extends);
        Assert.Empty(Assert.Single(theme.Styles).Items);
        Assert.Single(theme.Properties);
        NodeStatementSyntax item = Assert.IsType<NodeStatementSyntax>(window.Items[0]);
        Assert.Equal("Kit.Card", Assert.IsType<StyleSyntax>(item.Statement).ForWidget);
        Assert.Equal(2, window.Items.Count);
    }

    [Theory]
    [InlineData("style X extends\n", "expected the name of a style after 'extends'", "style Pill extends Rounded")]
    [InlineData("style X extends\n  Color: #fff\n", "expected the name of a style after 'extends'", null)]
    [InlineData("style X extends A,\n", "expected the name of a style after ','", "trailing")]
    [InlineData("style X extends A B\n", "expected ',' or end of line", "separate")]
    [InlineData("style X extends A for Button\n", "'for' comes before 'extends'", null)]
    [InlineData("style extends A\n", "needs a name or 'for' before 'extends'", null)]
    [InlineData("style X extends if\n", "keyword 'if'", null)]
    [InlineData("style X extends Kit.\n", "directly after '.'", "touch both names")]
    [InlineData("style X extends Kit. Card\n", "directly after '.'", null)]
    [InlineData("style X for\n  Color: #fff\n", "expected a widget name", null)]
    [InlineData("style X Base\n  Color: #fff\n", "expected a new line and an indented block", null)]
    [InlineData("style X: Base\n  Color: #fff\n", "expected a new line and an indented block", "extends Base")]
    [InlineData("style X\n", "expected a new line and an indented block", null)]
    [InlineData("theme T extends\n  Accent: #fff\n", "expected a theme name after 'extends'", "Dark or Light")]
    public void RejectsMalformedStylesAndThemes(string source, string message, string? hint)
        => AssertError(source, message, hint);

    private StyleSyntax ParseStyle(string source)
        => Assert.IsType<StyleSyntax>(Assert.Single(fixture.ParseModule(source)));

    private void AssertError(string source, string message, string? hint)
    {
        Diagnostic first = fixture.Parse(source).Diagnostics[0];

        Assert.Contains(message, first.Message, StringComparison.Ordinal);
        if (hint is not null)
        {
            Assert.Contains(hint, first.Hint, StringComparison.Ordinal);
        }
    }
}
