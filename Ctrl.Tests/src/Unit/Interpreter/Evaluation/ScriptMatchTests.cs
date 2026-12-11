namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ScriptMatchTests
{
    private readonly ScriptHarness harness = new();

    private readonly string declarations = "enumeration Color2\n  Red\n  Green\n\nenumeration Other\n  Red\n\nrecord Point\n  X: Integer\n  Y: Integer = 0\n";

    private Task<string> Match(string subject, params string[] arms)
        => harness.Eval("match " + subject + "\n" + string.Join('\n', arms.Select(arm => "  " + arm)), declarations);

    [Theory]
    [InlineData("0", "0 => \"zero\"", "\"zero\"")]
    [InlineData("1", "0 => \"zero\"\n1 => \"one\"", "\"one\"")]
    [InlineData("\"a\"", "\"a\" => 1\n_ => 2", "1")]
    [InlineData("true", "true => 1\nfalse => 2", "1")]
    [InlineData("null", "null => \"nothing\"\n_ => \"x\"", "\"nothing\"")]
    [InlineData("2.0", "2 => \"two\"\n_ => \"other\"", "\"two\"")]
    [InlineData("-1", "-1 => \"minus\"\n_ => \"other\"", "\"minus\"")]
    [InlineData("7", "x => x * 2", "14")]
    [InlineData("7", "_ => \"any\"", "\"any\"")]
    public async Task LiteralBindingAndWildcardPatternsMatch(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Theory]
    [InlineData("5", "1..=9 => \"digit\"", "\"digit\"")]
    [InlineData("9", "1..9 => \"no\"\n_ => \"end\"", "\"end\"")]
    [InlineData("9", "1..=9 => \"yes\"", "\"yes\"")]
    [InlineData("0", "..0 => \"neg\"\n_ => \"other\"", "\"other\"")]
    [InlineData("-3", "..0 => \"neg\"\n_ => \"other\"", "\"neg\"")]
    [InlineData("100", "100.. => \"big\"", "\"big\"")]
    [InlineData("99", "100.. => \"big\"\n_ => \"small\"", "\"small\"")]
    [InlineData("-5", "-10..-1 => \"neg range\"", "\"neg range\"")]
    [InlineData("0", "..=0 => \"upto\"", "\"upto\"")]
    [InlineData("2.5", "1..=9 => \"digit\"\n_ => \"float\"", "\"float\"")]
    [InlineData("0.5", "0.0..=1.0 => \"unit\"", "\"unit\"")]
    [InlineData("\"x\"", "1..=9 => \"digit\"\n_ => \"text\"", "\"text\"")]
    public async Task RangePatternsMatchNumbers(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Theory]
    [InlineData("\"y\"", "\"yes\" | \"y\" => \"agree\"", "\"agree\"")]
    [InlineData("3", "1 | 2 => \"low\"\n3 | 4 => \"mid\"", "\"mid\"")]
    [InlineData("Color2.Green", "Color2.Red | Color2.Green => \"warm\"", "\"warm\"")]
    [InlineData("Color2.Green", "Color2.Red => \"red\"\nColor2.Green => \"green\"", "\"green\"")]
    [InlineData("Color2.Red", "Other.Red => \"other\"\nColor2.Red => \"mine\"", "\"mine\"")]
    public async Task AlternativesAndEnumerationPatternsMatch(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Theory]
    [InlineData("[]", "[] => \"empty\"", "\"empty\"")]
    [InlineData("[1]", "[] => \"empty\"\n[only] => \"one {only}\"", "\"one 1\"")]
    [InlineData("[1, 2, 3]", "[first, ...rest] => \"{first} {rest}\"", "\"1 [2, 3]\"")]
    [InlineData("[1]", "[first, ...rest] => \"{first} {rest}\"", "\"1 []\"")]
    [InlineData("[1, 2, 3]", "[first, ...middle, last] => \"{first} {middle} {last}\"", "\"1 [2] 3\"")]
    [InlineData("[1, 2]", "[a, b, c] => \"three\"\n[a, b] => \"two\"", "\"two\"")]
    [InlineData("[1, \"x\"]", "[1, \"x\"] => \"exact\"", "\"exact\"")]
    [InlineData("[[1, 2], 3]", "[[a, b], c] => a + b + c", "6")]
    [InlineData("5", "[a] => 1\n_ => 2", "2")]
    public async Task ListPatternsMatchShapeAndBindRest(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Theory]
    [InlineData("Map(kind: \"error\", message: \"boom\")", "Map(kind: \"error\", message) => \"error {message}\"", "\"error boom\"")]
    [InlineData("Map(a: 1)", "Map(b) => \"has b\"\n_ => \"no b\"", "\"no b\"")]
    [InlineData("Map(a: 1, b: 2)", "Map(a, ...others) => others", "Map(b: 2)")]
    [InlineData("Map(a: 1)", "Map(a: x, b: y) => 1\nMap(a: x) => x", "1")]
    [InlineData("Map(isDirectory: true, name: \"src\")", "Map(isDirectory: true, name) => \"dir {name}\"", "\"dir src\"")]
    [InlineData("Map(a: Map(b: 4))", "Map(a: Map(b)) => b", "4")]
    [InlineData("[1]", "Map(a) => 1\n_ => 2", "2")]
    public async Task MapPatternsMatchKeysAndBindBareNames(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Theory]
    [InlineData("Point(1, 2)", "Point(X: 1, Y: y) => \"x1 y{y}\"", "\"x1 y2\"")]
    [InlineData("Point(1, 2)", "Point(X: 5) => \"five\"\nPoint(X: x) => \"x{x}\"", "\"x1\"")]
    [InlineData("Point(1, 2)", "Point(X: x, ...others) => others", "Map(Y: 2)")]
    [InlineData("Point(X: 3)", "Point(Y: 0..=9, X: x) => x", "3")]
    [InlineData("5", "Point(X: x) => 1\n_ => 2", "2")]
    public async Task RecordPatternsMatchFieldsExplicitly(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Theory]
    [InlineData("1", "is Integer => \"int\"", "\"int\"")]
    [InlineData("\"s\"", "is Integer => \"int\"\nis Text => \"string\"", "\"string\"")]
    [InlineData("2.5", "is Number | Condition => \"fb\"", "\"fb\"")]
    [InlineData("true", "is Number | Condition => \"fb\"", "\"fb\"")]
    [InlineData("[1]", "is List => \"list\"", "\"list\"")]
    [InlineData("Point(1)", "is Point => \"point\"", "\"point\"")]
    [InlineData("Color2.Red", "is Color2 => \"mine\"", "\"mine\"")]
    [InlineData("Color2.Red", "is Other => \"other\"\n_ => \"neither\"", "\"neither\"")]
    [InlineData("null", "is Integer? => \"maybe\"", "\"maybe\"")]
    public async Task TypePatternsTestTypes(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Fact]
    public async Task EqualityPatternsCompareWithAnExistingValue()
        => Assert.Equal("\"limit\"", await harness.Eval("let limit = 10\nmatch 10\n  == limit => \"limit\"\n  _ => \"other\""));

    [Fact]
    public async Task EqualityPatternsAcceptExpressions()
        => Assert.Equal("\"sum\"", await harness.Eval("match 5\n  == 2 + 3 => \"sum\"\n  _ => \"other\""));

    [Theory]
    [InlineData("-5", "n if n < 0 => \"neg\"\nn => \"pos\"", "\"neg\"")]
    [InlineData("5", "n if n < 0 => \"neg\"\nn => \"pos\"", "\"pos\"")]
    [InlineData("[1, 2]", "[a, b] if a > b => \"desc\"\n[a, b] => \"asc\"", "\"asc\"")]
    [InlineData("\"hello world\"", "text if text is Text && text.Length > 5 => \"long\"\n_ => \"short\"", "\"long\"")]
    [InlineData("3", "1 | 3 if false => \"no\"\n_ => \"yes\"", "\"yes\"")]
    public async Task GuardsFollowAnyPattern(string subject, string arm, string expected)
        => Assert.Equal(expected, await Match(subject, arm.Split('\n')));

    [Fact]
    public async Task ArmsAreTriedInOrder()
        => Assert.Equal("\"first\"", await Match("1", "_ => \"first\"", "1 => \"second\""));

    [Fact]
    public async Task AMultiLineArmBodyIsABlockWhoseLastExpressionIsTheValue()
        => Assert.Equal("\"a-b\"", await Match("1", "1 =>", "  let a = \"a\"", "  \"{a}-b\""));

    [Fact]
    public async Task NoMatchingArmIsAMatchError()
    {
        ScriptException exception = await harness.Fails("match 5\n  1 => \"one\"");

        Assert.Equal("MatchError", exception.Error.Kind.Name);
        Assert.Contains("5", exception.Message);
    }

    [Fact]
    public async Task BindingsOfAnArmDoNotLeakIntoLaterCode()
        => Assert.Equal("ReferenceError", await harness.FailureKind("match 1\n  x => x\nx"));

    [Fact]
    public async Task AnArmBindingShadowsAnOuterVariableOfTheSameName()
        => Assert.Equal("[9, 1]", await harness.Eval("let x = 1\nlet seen =\n  match 9\n    x => x\n[seen, x]"));

    [Fact]
    public async Task MatchAsTheLastStatementOfAFunctionIsItsResult()
        => Assert.Equal("\"B\"", await harness.Eval("Grade(85)", "function Grade(score)\n  match score\n    90.. => \"A\"\n    80..=89 => \"B\"\n    _ => \"C\""));

    [Fact]
    public async Task UnknownRecordInAPatternIsAReferenceError()
        => Assert.Equal("ReferenceError", await harness.FailureKind("match 1\n  Missing(X: x) => x"));

    [Fact]
    public async Task UnknownFieldInARecordPatternIsAnError()
        => Assert.Equal("TypeError", await harness.FailureKind("match Point(1)\n  Point(Z: z) => z", declarations));
}
