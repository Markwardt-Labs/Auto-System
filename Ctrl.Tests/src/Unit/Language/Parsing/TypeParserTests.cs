namespace Markwardt.ControlScript.Tests;

public sealed class TypeParserTests
{
    private readonly ParserFixture fixture = new();

    [Theory]
    [InlineData("Function", "Function")]
    [InlineData("Function?", "Function?")]
    [InlineData("Function()", "fn[]")]
    [InlineData("Function()?", "fn[]?")]
    [InlineData("Function(Item)", "fn[Item]")]
    [InlineData("Function(String, Integer) -> Boolean", "fn[String,Integer]:Boolean")]
    [InlineData("Function() -> String?", "fn[]:String?")]
    [InlineData("Function() -> String | Integer?", "fn[]:union[String,Integer?]")]
    [InlineData("Function(A) | String", "union[fn[A],String]")]
    [InlineData("Function(A)? | String", "union[fn[A]?,String]")]
    [InlineData("String | Function(A) -> B | C", "union[String,fn[A]:union[B,C]]")]
    [InlineData("Function() -> Function(A) -> B", "fn[]:fn[A]:B")]
    [InlineData("(Function(Item) -> String)?", "group[fn[Item]:String]?")]
    [InlineData("(String)", "group[String]")]
    [InlineData("(A | B)?", "group[union[A,B]]?")]
    [InlineData("A | (B | C)", "union[A,group[union[B,C]]]")]
    [InlineData("(Function(A) -> B) | C", "union[group[fn[A]:B],C]")]
    [InlineData("List<Function(Item)>", "List<fn[Item]>")]
    [InlineData("List<Function()>?", "List<fn[]>?")]
    [InlineData("List<Function(List<List<Item>>) -> Map<Integer>>", "List<fn[List<List<Item>>]:Map<Integer>>")]
    [InlineData("List<(Function() -> String?)?>", "List<group[fn[]:String?]?>")]
    [InlineData("Function(Function(A) -> B, (C | D)) -> E", "fn[fn[A]:B,group[union[C,D]]]:E")]
    [InlineData("Function(\n  String,\n  Integer\n) -> Boolean", "fn[String,Integer]:Boolean")]
    public void ParsesTypesInEveryAnnotationPosition(string type, string expected)
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule(
            $"let a: {type} = x\nconstant b: {type} = x\nstate c: {type} = x\nfunction F(d: {type}, e: {type} = x, ...f: {type}) -> {type}\n  x\nrecord R\n  g: {type}\nlet h = x is {type}\n");
        FunctionDeclarationSyntax function = (FunctionDeclarationSyntax)statements[3];
        TypeSyntax?[] types =
        [
            ((VariableDeclarationSyntax)statements[0]).Type,
            ((VariableDeclarationSyntax)statements[1]).Type,
            ((StateDeclarationSyntax)statements[2]).Type,
            .. function.Parameters.Select(parameter => parameter.Type),
            function.ReturnType,
            ((RecordSyntax)statements[4]).Fields[0].Type,
            ((IsExpressionSyntax)((VariableDeclarationSyntax)statements[5]).Value).Type,
        ];

        Assert.All(types, parsed => Assert.Equal(expected, Describe(parsed!)));
    }

    [Fact]
    public void ParsesFunctionTypesBeforeABodyAndInPatterns()
    {
        FunctionDeclarationSyntax function = (FunctionDeclarationSyntax)fixture.ParseModule("function F() -> Function(A) -> B => x\n")[0];
        MatchStatementSyntax match = (MatchStatementSyntax)fixture.ParseModule("match v\n  is Function(A) -> B => 1\n  is Function() | is String => 2\n")[0];

        Assert.Equal("fn[A]:B", Describe(function.ReturnType!));
        Assert.Equal("fn[A]:B", Describe(Assert.IsType<TypePatternSyntax>(match.Arms[0].Pattern).Type));
        Assert.Equal(2, Assert.IsType<AlternativesPatternSyntax>(match.Arms[1].Pattern).Alternatives.Count);
    }

    [Fact]
    public void ParsesFunctionTypesInTheParametersOfALambda()
        => Assert.IsType<LambdaExpressionSyntax>(fixture.ParseExpression("(f: Function(A) -> B, g: (Function())?) => f"));

    [Fact]
    public void SpansTypesIncludingTheirParentheses()
    {
        string source = "let a: (Function(Item) -> String)? = x\n";
        TypeSyntax type = ((VariableDeclarationSyntax)fixture.ParseModule(source)[0]).Type!;

        Assert.Equal("(Function(Item) -> String)?", source[type.Span.Start.Offset..type.Span.End.Offset]);
        Assert.Equal("Function(Item) -> String", source[((GroupTypeSyntax)type).Inner.Span.Start.Offset..((GroupTypeSyntax)type).Inner.Span.End.Offset]);
    }

    [Theory]
    [InlineData("let a: List<List<Integer>> = x\n")]
    [InlineData("let a: List<Integer> = x\n")]
    public void LexesClosingAngleBracketsAlone(string source)
        => Assert.Single(fixture.ParseModule(source));

    [Theory]
    [InlineData("let a: List<Integer>= x\n", "found '>='", "space between '>' and '='")]
    [InlineData("let a: List<Function()>= x\n", "found '>='", "space between")]
    [InlineData("let a: Function( = x\n", "unclosed '('", "close the parameter types")]
    [InlineData("function F(a: Function(Item\n  x\n", "unclosed '('", null)]
    [InlineData("let a: Function(Item = x\n", "unclosed '('", "Function(Item)")]
    [InlineData("function F(a: Function(Item b)) => a\n", "parameter types of 'Function('", null)]
    [InlineData("function F(a: Function(count: Integer)) => a\n", "only the parameter types", "not Function(count: Integer)")]
    [InlineData("function F(a: Function(A,)) => a\n", "expected a type after ','", "trailing")]
    [InlineData("function F(a: Function(A) => B) => a\n", "expected '->'", "Function(A) -> R")]
    [InlineData("let a: Function(A) => B = x\n", "expected '->'", null)]
    [InlineData("state a: Function(A) => B = x\n", "expected '->'", null)]
    [InlineData("record R\n  a: Function(A) => B\n", "expected '->'", null)]
    [InlineData("let a: Function(A) -> = x\n", "expected a return type after '->'", "leave '->' out")]
    [InlineData("let a: (Item) -> String = x\n", "'->' is only allowed after 'Function(...)'", "Function(A, B) -> R")]
    [InlineData("let a: () -> String = x\n", "expected a type between the parentheses", "Function()")]
    [InlineData("let a: (A, B) -> C = x\n", "group a single type", "Function(A, B) -> R")]
    [InlineData("let a: (A -> B) = x\n", "'->' is only allowed after", null)]
    [InlineData("let a: Function -> B = x\n", "'->' is only allowed after", null)]
    [InlineData("let a: Function (A) = x\n", "no space before '('", "not Function (Item)")]
    [InlineData("let a: Function<A> = x\n", "takes no type argument", "in parentheses")]
    [InlineData("let a: (String = x\n", "unclosed '('", null)]
    public void ExplainsMalformedTypes(string source, string message, string? hint)
    {
        Diagnostic first = fixture.Parse(source).Diagnostics[0];

        Assert.Contains(message, first.Message, StringComparison.Ordinal);
        if (hint is not null)
        {
            Assert.Contains(hint, first.Hint, StringComparison.Ordinal);
        }
    }

    private string Describe(TypeSyntax type)
        => type switch
        {
            NamedTypeSyntax named => named.Name + (named.Argument is null ? string.Empty : $"<{Describe(named.Argument)}>") + (named.IsNullable ? "?" : string.Empty),
            UnionTypeSyntax union => $"union[{string.Join(',', union.Members.Select(Describe))}]",
            FunctionTypeSyntax function => $"fn[{string.Join(',', function.Parameters.Select(Describe))}]" + (function.IsNullable ? "?" : string.Empty) + (function.ReturnType is null ? string.Empty : ":" + Describe(function.ReturnType)),
            GroupTypeSyntax group => $"group[{Describe(group.Inner)}]" + (group.IsNullable ? "?" : string.Empty),
            _ => type.GetType().Name,
        };
}
