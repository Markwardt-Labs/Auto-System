namespace Markwardt.ControlScript.Tests;

public sealed class ScriptExpressionTests
{
    private readonly ScriptHarness harness = new();

    [Theory]
    [InlineData("42", "42")]
    [InlineData("1_000", "1000")]
    [InlineData("0xFF", "255")]
    [InlineData("0b1010", "10")]
    [InlineData("3.14", "3.14")]
    [InlineData("1e3", "1000.0")]
    [InlineData("2.5e-3", "0.0025")]
    [InlineData("true", "true")]
    [InlineData("false", "false")]
    [InlineData("null", "null")]
    [InlineData("\"text\"", "\"text\"")]
    [InlineData("r\"C:\\path\\{x}\"", "\"C:\\\\path\\\\\\{x\\}\"")]
    [InlineData("\"tab\\there\"", "\"tab\\there\"")]
    [InlineData("\"\\u{1F600}\"", "\"😀\"")]
    [InlineData("#ff0000", "#ff0000")]
    [InlineData("#f00", "#ff0000")]
    [InlineData("#00000080", "#00000080")]
    [InlineData("250Milliseconds", "250Milliseconds")]
    [InlineData("2Minutes", "2Minutes")]
    [InlineData("1Hour", "1Hour")]
    [InlineData("3Days", "3Days")]
    [InlineData("1Second", "1Second")]
    [InlineData("50%", "50%")]
    [InlineData("[1, 2, 3]", "[1, 2, 3]")]
    [InlineData("[]", "[]")]
    [InlineData("Map(name: \"a\", count: 2)", "Map(name: \"a\", count: 2)")]
    [InlineData("Map()", "Map()")]
    public async Task LiteralsEvaluateToTheirValues(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression));

    [Theory]
    [InlineData("1 + 2", "3")]
    [InlineData("5 - 7", "-2")]
    [InlineData("6 * 7", "42")]
    [InlineData("7 / 2", "3.5")]
    [InlineData("6 / 2", "3.0")]
    [InlineData("7 % 3", "1")]
    [InlineData("-7 % 3", "2")]
    [InlineData("2 ** 10", "1024")]
    [InlineData("2 ** 3 ** 2", "512")]
    [InlineData("-2 ** 2", "-4")]
    [InlineData("1 + 2 * 3", "7")]
    [InlineData("(1 + 2) * 3", "9")]
    [InlineData("1 + 2.5", "3.5")]
    [InlineData("\"a\" + \"b\"", "\"ab\"")]
    [InlineData("[1] + [2, 3]", "[1, 2, 3]")]
    [InlineData("1Second + 500Milliseconds", "1500Milliseconds")]
    [InlineData("2 * 150Milliseconds", "300Milliseconds")]
    [InlineData("200 * 50%", "100.0")]
    [InlineData("-(3)", "-3")]
    [InlineData("10 % 3 == 1", "true")]
    public async Task ArithmeticFollowsTheOperatorTable(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression));

    [Theory]
    [InlineData("1 < 2", "true")]
    [InlineData("2 <= 2", "true")]
    [InlineData("3 > 4", "false")]
    [InlineData("4 >= 4", "true")]
    [InlineData("1 == 1.0", "true")]
    [InlineData("1 != 2", "true")]
    [InlineData("\"a\" < \"b\"", "true")]
    [InlineData("[1, 2] == [1, 2]", "true")]
    [InlineData("Map(a: 1) == Map(a: 1)", "true")]
    [InlineData("1 == \"1\"", "false")]
    [InlineData("null == null", "true")]
    [InlineData("true && false", "false")]
    [InlineData("true || false", "true")]
    [InlineData("!true", "false")]
    [InlineData("!null", "true")]
    [InlineData("null || true", "true")]
    [InlineData("null && true", "false")]
    [InlineData("1 < 2 && 2 < 3", "true")]
    [InlineData("1Second < 2Seconds", "true")]
    public async Task ComparisonAndLogicYieldBooleans(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression));

    [Theory]
    [InlineData("false && Fail()")]
    [InlineData("true || Fail()")]
    [InlineData("1 ?? Fail()")]
    public async Task ShortCircuitOperatorsSkipTheRightSide(string expression)
        => Assert.NotNull(await harness.Run(expression, "function Fail() => throw \"evaluated\""));

    [Theory]
    [InlineData("null ?? 5", "5")]
    [InlineData("3 ?? 5", "3")]
    [InlineData("null ?? null ?? 7", "7")]
    [InlineData("let a = null\na ??= 4\na", "4")]
    [InlineData("let a = 1\na ??= 4\na", "1")]
    [InlineData("let a = null\nlet b = a?.Length\nb", "null")]
    [InlineData("let a = \"abc\"\na?.Length", "3")]
    [InlineData("let a = null\na?[0]", "null")]
    [InlineData("let a = [5]\na?[0]", "5")]
    [InlineData("let f = null\nf?.(3)", "null")]
    [InlineData("let f = x => x + 1\nf?.(3)", "4")]
    [InlineData("let a = null\na?.Length.Foo", "null")]
    public async Task NullHandlingOperatorsWork(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Theory]
    [InlineData("[1, 2, 3, 4, 5][1..3]", "[2, 3]")]
    [InlineData("[1, 2, 3, 4, 5][..2]", "[1, 2]")]
    [InlineData("[1, 2, 3, 4, 5][2..]", "[3, 4, 5]")]
    [InlineData("[1, 2, 3, 4, 5][..]", "[1, 2, 3, 4, 5]")]
    [InlineData("[1, 2, 3, 4, 5][1..=3]", "[2, 3, 4]")]
    [InlineData("[1, 2, 3][-1]", "3")]
    [InlineData("[1, 2, 3][-3..]", "[1, 2, 3]")]
    [InlineData("\"hello\"[1..3]", "\"el\"")]
    [InlineData("\"hello\"[-1]", "\"o\"")]
    [InlineData("\"héllo\"[1]", "\"é\"")]
    [InlineData("Map(a: 1)[\"a\"]", "1")]
    [InlineData("Map(a: 1)[\"b\"]", "null")]
    [InlineData("Map(a: 1).a", "1")]
    [InlineData("Map(a: 1).b", "null")]
    public async Task IndexingAndSlicingFollowTheSpec(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression));

    [Theory]
    [InlineData("3 in [1, 2, 3]", "true")]
    [InlineData("4 in [1, 2, 3]", "false")]
    [InlineData("\"a\" in Map(a: 1)", "true")]
    [InlineData("\"ell\" in \"hello\"", "true")]
    [InlineData("5 in 1..10", "true")]
    [InlineData("10 in 1..10", "false")]
    [InlineData("10 in 1..=10", "true")]
    [InlineData("1 is Integer", "true")]
    [InlineData("1 is Float", "false")]
    [InlineData("1 is Number", "true")]
    [InlineData("\"a\" is String", "true")]
    [InlineData("null is Null", "true")]
    [InlineData("[1] is List", "true")]
    [InlineData("[1] is List<Integer>", "true")]
    [InlineData("[\"a\"] is List<Integer>", "false")]
    [InlineData("1 is Integer | String", "true")]
    [InlineData("\"x\" is Integer?", "false")]
    [InlineData("null is Integer?", "true")]
    [InlineData("Map(a: 1) is Map", "true")]
    [InlineData("(x => x) is Function", "true")]
    public async Task MembershipAndTypeTestsWork(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression));

    [Theory]
    [InlineData("let name = \"Ada\"\n\"Hello {name}\"", "\"Hello Ada\"")]
    [InlineData("\"{1 + 2}\"", "\"3\"")]
    [InlineData("\"{\"nested\".ToUpperCase()}\"", "\"NESTED\"")]
    [InlineData("let x = null\n\"{x ?? \"none\"}\"", "\"none\"")]
    [InlineData("\"\\{literal\\}\"", "\"\\{literal\\}\"")]
    [InlineData("\"{[1, 2]}\"", "\"[1, 2]\"")]
    [InlineData("\"{1.5}\"", "\"1.5\"")]
    [InlineData("\"{true}\"", "\"true\"")]
    [InlineData("\"{null}\"", "\"null\"")]
    [InlineData("\"a{\"b{\"c\"}\"}\"", "\"abc\"")]
    public async Task InterpolationConvertsWithToString(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Theory]
    [InlineData("[...[1, 2], 3, ...[4]]", "[1, 2, 3, 4]")]
    [InlineData("[...(1..4)]", "[1, 2, 3]")]
    [InlineData("[...\"ab\"]", "[\"a\", \"b\"]")]
    [InlineData("Map(...Map(a: 1), b: 2)", "Map(a: 1, b: 2)")]
    [InlineData("Map(...Map(a: 1, b: 1), b: 2)", "Map(a: 1, b: 2)")]
    [InlineData("let a = 1\nlet b = 2\nMap(a, b)", "Map(a: 1, b: 2)")]
    [InlineData("let a = 1\nMap(x: 0, a)", "Map(x: 0, a: 1)")]
    [InlineData("Math.Maximum(...[3, 9])", "9")]
    public async Task SpreadsAndMapShorthandExpand(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Theory]
    [InlineData("if true then 1 else 2", "1")]
    [InlineData("if false then 1 else 2", "2")]
    [InlineData("if null then 1 else 2", "2")]
    [InlineData("if false then 1", "null")]
    [InlineData("if false then 1 else if false then 2 else 3", "3")]
    [InlineData("if false then 1 else if true then 2 else 3", "2")]
    [InlineData("let x = 5\nif x > 3 then \"big\" else \"small\"", "\"big\"")]
    public async Task InlineConditionalsYieldValues(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Theory]
    [InlineData("1 |> Double", "2")]
    [InlineData("3 |> Add(4)", "7")]
    [InlineData("3 |> Double |> Double", "12")]
    [InlineData("150 |> Math.Clamp(0, 100)", "100")]
    [InlineData("[3, 1, 2] |> Sorted", "null")]
    [InlineData("4 |> (x => x * 3)", "12")]
    public async Task PipesPassTheLeftSideAsTheFirstArgument(string body, string expected)
    {
        string[] declarations = ["function Double(value) => value * 2", "function Add(first, second) => first + second", "function Sorted(values) => null"];
        Assert.Equal(expected, await harness.Eval(body, declarations));
    }

    [Theory]
    [InlineData("let n = \"a b\"\n`echo {n}`", "`echo 'a b'`")]
    [InlineData("let n = 5\n`sleep {n}`", "`sleep '5'`")]
    [InlineData("let n = \"it's\"\n`echo {n}`", "`echo 'it'\\\\''s'`")]
    [InlineData("let items = [\"a\", \"b c\"]\n`ls {items}`", "`ls 'a' 'b c'`")]
    [InlineData("let flags = \"-l -a\"\n`ls {!flags}`", "`ls -l -a`")]
    [InlineData("`git log`", "`git log`")]
    public async Task CommandLiteralsQuoteInterpolatedValues(string body, string expected)
        => Assert.Equal(expected, await harness.Eval(body));

    [Fact]
    public async Task NullInACommandIsAnError()
        => Assert.Equal("ValueError", await harness.FailureKind("let n = null\n`echo {n}`"));

    [Fact]
    public async Task ARangeIsIterableAndHasInclusiveAndExclusiveForms()
    {
        Assert.Equal("[0, 1, 2]", await harness.Eval("[...(0..3)]"));
        Assert.Equal("[0, 1, 2, 3]", await harness.Eval("[...(0..=3)]"));
    }

    [Fact]
    public async Task StringMethodsAndPropertiesWork()
    {
        Assert.Equal("5", await harness.Eval("\"hello\".Length"));
        Assert.Equal("\"HELLO\"", await harness.Eval("\"hello\".ToUpperCase()"));
        Assert.Equal("[\"a\", \"b\"]", await harness.Eval("\"a,b\".Split(\",\")"));
    }

    [Fact]
    public async Task MethodsOnListsReceiveLambdasAndImplicitLambdas()
    {
        Assert.Equal("[2, 4, 6]", await harness.Eval("[1, 2, 3].Select(x => x * 2)"));
        Assert.Equal("[2, 4, 6]", await harness.Eval("[1, 2, 3].Select(_ * 2)"));
        Assert.Equal("[2, 3]", await harness.Eval("[1, 2, 3].Where(_ > 1)"));
        Assert.Equal("[false, true]", await harness.Eval("[true, false].Select(!_)"));
    }

    [Fact]
    public async Task MemberAccessOnNullIsATypeError()
        => Assert.Equal("TypeError", await harness.FailureKind("let a = null\na.Length"));

    [Fact]
    public async Task ConditionsMustBeBooleanOrNull()
    {
        Assert.Equal("TypeError", await harness.FailureKind("if 1 then 2 else 3"));
        Assert.Equal("TypeError", await harness.FailureKind("\"x\" && true"));
    }

    [Fact]
    public async Task MixingStringsAndNumbersInAdditionIsATypeError()
        => Assert.Equal("TypeError", await harness.FailureKind("1 + \"one\""));

    [Fact]
    public async Task DivisionByZeroIsAnArithmeticError()
        => Assert.Equal("ArithmeticError", await harness.FailureKind("1 / 0"));

    [Fact]
    public async Task IndexOutOfRangeIsAnIndexError()
        => Assert.Equal("IndexError", await harness.FailureKind("[1][5]"));

    [Fact]
    public async Task UnknownNamesAreReferenceErrorsWithSuggestions()
    {
        ScriptException exception = await harness.Fails("let counter = 1\ncountr");

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
        Assert.Contains("'countr'", exception.Message);
        Assert.Contains("counter", exception.Message);
    }

    [Fact]
    public async Task IntegerOverflowIsAnArithmeticError()
        => Assert.Equal("ArithmeticError", await harness.FailureKind("9223372036854775807 + 1"));

    [Fact]
    public async Task CallingANonFunctionIsATypeError()
        => Assert.Equal("TypeError", await harness.FailureKind("let x = 1\nx()"));
}
