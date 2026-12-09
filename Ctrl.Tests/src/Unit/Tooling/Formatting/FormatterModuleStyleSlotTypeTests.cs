namespace Markwardt.ControlScript.Tests;

public sealed class FormatterModuleStyleSlotTypeTests
{
    private readonly IFormatter formatter = new Formatter(new SourceReader(new ISourceParser.Factory().Create(), new Lexer(new LayoutPass()), new SyntaxWalker()), new SyntaxComparer(), new DocBuilder(), new DocPrinter());
    private readonly ParserFixture parser = new();

    [Theory]
    [InlineData("import   styles   from   \"Library/Theme\"\n", "import styles from \"Library/Theme\"\n")]
    [InlineData("import styles  as  palette from \"Colors\"\n", "import styles as palette from \"Colors\"\n")]
    [InlineData("import styles,Card from \"Colors\"\n", "import styles, Card from \"Colors\"\n")]
    [InlineData("import styles from \"A\" // looks\nimport \"A\" as Kit\n", "import styles from \"A\" // looks\nimport \"A\" as Kit\n")]
    public void FormatsImports(string input, string expected)
        => AssertFormats(input, expected);

    [Theory]
    [InlineData("window W\n    Kit.Card(\"Disks\" , subtitle:\"x\")\n        Width:1\n    Kit.Card   item.Name\n    Kit.Card  \"x\"=>Go()\n    Text   todo.Description\n", "window W\n  Kit.Card(\"Disks\", subtitle: \"x\")\n    Width: 1\n  Kit.Card item.Name\n  Kit.Card \"x\" => Go()\n  Text todo.Description\n")]
    [InlineData("window W\n  match m\n    Mode.A =>   Kit.List(items)\n    Mode.B =>\n        Kit.Grid\n    Mode.C =>\n      Kit.Page\n        Width: 1\n", "window W\n  match m\n    Mode.A => Kit.List(items)\n    Mode.B => Kit.Grid\n    Mode.C =>\n      Kit.Page\n        Width: 1\n")]
    public void FormatsQualifiedNodeNames(string input, string expected)
        => AssertFormats(input, expected);

    [Theory]
    [InlineData("style   Primary  for Button   extends Rounded ,Kit.Wide\n    Color:#fff\n", "style Primary for Button extends Rounded, Kit.Wide\n  Color: #fff\n")]
    [InlineData("style Pill extends Rounded,\n    Wide\nstyle for Kit.Card extends   Kit.Base\n\nstyle B extends A // why\n// next\nstyle C extends A\n", "style Pill extends Rounded, Wide\nstyle for Kit.Card extends Kit.Base\n\nstyle B extends A // why\n// next\nstyle C extends A\n")]
    [InlineData("style Pill extends Rounded\n    // nothing yet\n    Color: #fff\n", "style Pill extends Rounded\n  // nothing yet\n  Color: #fff\n")]
    [InlineData("theme T   extends Kit.Ocean\n    style for Button   extends Rounded\n    style for Kit.Card\n        Width: 1\n    Accent: #fff\n", "theme T extends Kit.Ocean\n  style for Button extends Rounded\n  style for Kit.Card\n    Width: 1\n  Accent: #fff\n")]
    [InlineData("window W\n    style Big extends Kit.Base\n    Column\n", "window W\n  style Big extends Kit.Base\n  Column\n")]
    public void FormatsStylesAndThemes(string input, string expected)
        => AssertFormats(input, expected);

    [Theory]
    [InlineData("component P\n    Column\n        slot    Actions\n        slot\n\n        slot Footer\n", "component P\n  Column\n    slot Actions\n    slot\n\n    slot Footer\n")]
    [InlineData("window W\n    Page(\"x\")\n        slot   Actions\n            // add\n            Button \"Add\"=>Add()\n            slot\n        Text \"Main\"\n", "window W\n  Page(\"x\")\n    slot Actions\n      // add\n      Button \"Add\" => Add()\n      slot\n    Text \"Main\"\n")]
    [InlineData("component P\n  match m\n    Mode.A =>\n      slot Header\n    Mode.B =>\n      slot\n", "component P\n  match m\n    Mode.A =>\n      slot Header\n    Mode.B =>\n      slot\n")]
    public void FormatsSlots(string input, string expected)
        => AssertFormats(input, expected);

    [Theory]
    [InlineData("let a:Function(String,Integer)->Boolean=x\n", "let a: Function(String, Integer) -> Boolean = x\n")]
    [InlineData("state a : Function( )  ?  = null\n", "state a: Function()? = null\n")]
    [InlineData("component L(items:List<Item>,onPick:Function(Item),label:( Function(Item)->String )?=null)\n  Column\n", "component L(items: List<Item>, onPick: Function(Item), label: (Function(Item) -> String)? = null)\n  Column\n")]
    [InlineData("function F(...fs:List<Function()>)->Function(A)->B|C?\n  x\n", "function F(...fs: List<Function()>) -> Function(A) -> B | C?\n  x\n")]
    [InlineData("record R\n    a:(A|B)?\n    b:List<Function(List<(A)>)->Map<B>>\n", "record R\n  a: (A | B)?\n  b: List<Function(List<(A)>) -> Map<B>>\n")]
    [InlineData("let a = x is Function(A)->B\n", "let a = x is Function(A) -> B\n")]
    [InlineData("match v\n  is   Function(A,B) => 1\n", "match v\n  is Function(A, B) => 1\n")]
    [InlineData("let a: Function(\n  A,\n  B\n) = x\n", "let a: Function(A, B) = x\n")]
    public void FormatsTypes(string input, string expected)
        => AssertFormats(input, expected);

    [Theory]
    [InlineData("import styles from \"A\"\n", "import \"A\"\n")]
    [InlineData("style A extends B, C\n", "style A extends C, B\n")]
    [InlineData("style A extends B\n", "style A extends Kit.B\n")]
    [InlineData("component P\n  slot Header\n", "component P\n  slot Footer\n")]
    [InlineData("window W\n  slot A\n    Text \"x\"\n", "window W\n  slot A\n  Text \"x\"\n")]
    [InlineData("window W\n  Kit.Card\n", "window W\n  Other.Card\n")]
    [InlineData("let a: Function(A) = x\n", "let a: Function(A)? = x\n")]
    [InlineData("let a: Function(A) -> B? = x\n", "let a: (Function(A) -> B)? = x\n")]
    [InlineData("let a: Function(A, B) = x\n", "let a: Function(A) = x\n")]
    [InlineData("let a: Function() = x\n", "let a: Function = x\n")]
    public void TheComparerSeesEveryNewField(string first, string second)
        => Assert.False(new SyntaxComparer().AreEqual(parser.Parse(first).Tree, parser.Parse(second).Tree));

    private void AssertFormats(string input, string expected)
    {
        FormatResult first = formatter.Format("/app/Main.ctrl", input);
        Assert.True(first.Succeeded, string.Join('\n', first.Diagnostics));
        Assert.Equal(expected, first.Text);
        FormatResult second = formatter.Format("/app/Main.ctrl", first.Text);
        Assert.True(second.Succeeded);
        Assert.False(second.Changed);
        Assert.True(new SyntaxComparer().AreEqual(parser.Parse(input).Tree, parser.Parse(expected).Tree));
    }
}
