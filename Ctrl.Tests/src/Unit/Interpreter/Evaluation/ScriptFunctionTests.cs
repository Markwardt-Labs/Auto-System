namespace Markwardt.ControlScript.Tests;

public sealed class ScriptFunctionTests
{
    private readonly ScriptHarness harness = new();

    [Theory]
    [InlineData("Add(1, 2)", "3")]
    [InlineData("Add(1)", "2")]
    [InlineData("Add(first: 5, second: 6)", "11")]
    [InlineData("Add(second: 5, first: 1)", "6")]
    [InlineData("Add(1, second: 10)", "11")]
    public async Task ParametersBindPositionallyByNameAndWithDefaults(string call, string expected)
        => Assert.Equal(expected, await harness.Eval(call, "function Add(first, second = 1)\n  first + second"));

    [Theory]
    [InlineData("Pair(2)", "[2, 4]")]
    [InlineData("Pair(2, 5)", "[2, 5]")]
    [InlineData("Pair(3, double: 7)", "[3, 6]")]
    public async Task DefaultsAreEvaluatedAtCallTimeLeftToRightAndSeeEarlierParameters(string call, string expected)
        => Assert.Equal(expected, await harness.Eval(call, "function Pair(first, second = first * 2, double = second)\n  [first, second]"));

    [Fact]
    public async Task DefaultsAreReEvaluatedOnEveryCall()
    {
        string declarations = "let counter = 0\nfunction Tick()\n  counter += 1\n  counter\nfunction Use(value = Tick()) => value";

        Assert.Equal("[1, 2, 9]", await harness.Eval("[Use(), Use(), Use(9)]", declarations));
    }

    [Theory]
    [InlineData("Collect(1)", "[1, []]")]
    [InlineData("Collect(1, 2, 3)", "[1, [2, 3]]")]
    [InlineData("Collect(...[1, 2])", "[1, [2]]")]
    [InlineData("Collect(1, 2, separator: \"-\")", "[1, [2]]")]
    public async Task RestParametersCollectRemainingPositionalArguments(string call, string expected)
        => Assert.Equal(expected, await harness.Eval(call, "function Collect(first, ...rest, separator = \",\")\n  [first, rest]"));

    [Fact]
    public async Task ParametersAfterARestParameterAreNamedOnly()
        => Assert.Equal("\"1/2.3\"", await harness.Eval("Join(1, 2, 3, separator: \"/\")", "function Join(first, ...rest, separator = \",\")\n  \"{first}{separator}{rest.Join(\".\")}\""));

    [Theory]
    [InlineData("Add()", "is missing the argument 'first'")]
    [InlineData("Add(1, 2, 3)", "takes at most 2 arguments")]
    [InlineData("Add(1, third: 2)", "has no parameter 'third'")]
    [InlineData("Add(1, first: 2)", "received argument 'first' twice")]
    [InlineData("Add(frist: 2)", "Did you mean 'first'")]
    public async Task BadCallsAreTypeErrors(string call, string message)
    {
        ScriptException exception = await harness.Fails(call, "function Add(first, second = 1) => first + second");

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains(message, exception.Message);
    }

    [Fact]
    public async Task ClosuresCaptureVariablesByReference()
        => Assert.Equal("[11, 12, 21]", await harness.Eval("let a = MakeCounter(10)\nlet b = MakeCounter(20)\n[a(), a(), b()]", "function MakeCounter(start)\n  let current = start\n  function Next()\n    current += 1\n    current\n  Next"));

    [Fact]
    public async Task LambdasWorkInAllForms()
    {
        Assert.Equal("4", await harness.Eval("let f = x => x * 2\nf(2)"));
        Assert.Equal("5", await harness.Eval("let f = (a, b) => a + b\nf(2, 3)"));
        Assert.Equal("7", await harness.Eval("let f = () => 7\nf()"));
        Assert.Equal("11", await harness.Eval("let n = 10\nlet f = x => x + n\nn = 5\nf(6)"));
    }

    [Fact]
    public async Task FunctionsAreValues()
        => Assert.Equal("[6, 8]", await harness.Eval("Apply(Double, [3, 4])", "function Double(x) => x * 2\nfunction Apply(f, items) => items.Select(f)"));

    [Fact]
    public async Task NamedFunctionsWithFewerParametersWorkAsCallbacks()
        => Assert.Equal("[2, 4]", await harness.Eval("[1, 2].Select(Double)", "function Double(x) => x * 2"));

    [Fact]
    public async Task ACallbackMayDeclareFewerParametersThanTheCallerPasses()
    {
        Assert.Equal("[1, 2]", await harness.Eval("[1, 2].Where(x => true)"));
        Assert.Equal("[0, 1]", await harness.Eval("[5, 6].Select((item, index) => index)"));
        Assert.Equal("[5, 6]", await harness.Eval("[5, 6].Select(item => item)"));
    }

    [Fact]
    public async Task APlainCallWithTooManyArgumentsIsStillAnError()
        => Assert.Equal("TypeError", await harness.FailureKind("let f = x => x\nf(1, 2)"));

    [Theory]
    [InlineData("[1, 2, 3].Select(_ + 1)", "[2, 3, 4]")]
    [InlineData("[1, 2, 3].Where(_ % 2 == 1)", "[1, 3]")]
    [InlineData("[\" a \", \"b \"].Select(_.Trim())", "[\"a\", \"b\"]")]
    [InlineData("[[1, 2], [3]].Select(_.Length)", "[2, 1]")]
    [InlineData("[1, 2, 3].Where(!(_ == 2))", "[1, 3]")]
    [InlineData("[Map(n: 1), Map(n: 2)].Select(_.n)", "[1, 2]")]
    [InlineData("[1, 2].Select(\"v{_}\")", "[\"v1\", \"v2\"]")]
    [InlineData("[3, 1, 2].Sorted(-_)", "[3, 2, 1]")]
    public async Task AnUnderscoreInACallArgumentIsAOneParameterLambda(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression));

    [Fact]
    public async Task AnUnderscoreBelongsToTheNearestEnclosingArgument()
        => Assert.Equal("[[2, 4], [6, 8]]", await harness.Eval("[[1, 2], [3, 4]].Select(_.Select(_ * 2))"));

    [Fact]
    public async Task AnUnderscoreArgumentToAUserFunctionIsALambdaToo()
        => Assert.Equal("\"[X]\"", await harness.Eval("let f = Compose(_.ToUpperCase(), \"[{_}]\")\nf(\"x\")", "function Compose(first, second) => value => second(first(value))"));

    [Fact]
    public async Task AnUnderscoreOutsideAnArgumentIsAReferenceError()
        => Assert.Equal("ReferenceError", await harness.FailureKind("_ + 1"));

    [Fact]
    public async Task ParameterAnnotationsAreChecked()
    {
        ScriptException exception = await harness.Fails("Area(\"wide\")", "function Area(width: Number) => width");

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("Parameter 'width' of Area", exception.Message);
    }

    [Theory]
    [InlineData("Area(2)", "2.0")]
    [InlineData("Area(2.5)", "2.5")]
    public async Task IntegersWidenToFloatParameters(string call, string expected)
        => Assert.Equal(expected, await harness.Eval(call, "function Area(width: Float) => width"));

    [Fact]
    public async Task ReturnAnnotationsAreChecked()
    {
        ScriptException exception = await harness.Fails("Bad()", "function Bad() -> Integer\n  \"text\"");

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("The result of Bad", exception.Message);
    }

    [Fact]
    public async Task ReturnAnnotationsWidenIntegers()
        => Assert.Equal("3.0", await harness.Eval("Three()", "function Three() -> Float => 3"));

    [Fact]
    public async Task DefaultsAreCheckedAgainstTheAnnotationToo()
        => Assert.Equal("TypeError", await harness.FailureKind("Bad()", "function Bad(count: Integer = \"x\") => count"));

    [Fact]
    public async Task RecursionWorks()
        => Assert.Equal("120", await harness.Eval("Factorial(5)", "function Factorial(n: Integer) -> Integer => if n <= 1 then 1 else n * Factorial(n - 1)"));

    [Fact]
    public async Task MutualRecursionWorksThroughHoisting()
        => Assert.Equal("[true, false]", await harness.Eval("[IsEven(10), IsEven(7)]", "function IsEven(n) => if n == 0 then true else IsOdd(n - 1)\nfunction IsOdd(n) => if n == 0 then false else IsEven(n - 1)"));

    [Fact]
    public async Task FunctionsUseTheirDefiningScopeNotTheCallers()
        => Assert.Equal("1", await harness.Eval("let x = 2\nShow()", "let x = 1\nfunction Show() => x"));

    [Fact]
    public async Task ParametersAreMutableLocals()
        => Assert.Equal("3", await harness.Eval("Bump(1)", "function Bump(n)\n  n += 2\n  n"));

    [Fact]
    public async Task ExclusiveFunctionsIgnoreCallsWhileOneIsRunning()
    {
        IScriptProgram program = await harness.LoadText("@Exclusive\nfunction Slow()\n  Time.Sleep(1Second)\n  1\n");
        TaskCompletionSource gate = new();
        harness.Clock.Setup(clock => clock.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(new ValueTask(gate.Task));

        ValueTask<ScriptValue> first = program.CallFunction("Slow", CallArguments.Empty);
        ScriptValue second = await program.CallFunction("Slow", CallArguments.Empty);
        gate.SetResult();
        ScriptValue firstResult = await first;
        ScriptValue third = await program.CallFunction("Slow", CallArguments.Empty);

        Assert.Equal("null", second.Describe());
        Assert.Equal("1", firstResult.Describe());
        Assert.Equal("1", third.Describe());
    }

    [Fact]
    public async Task QueuedFunctionsRunOneAtATimeInArrivalOrder()
    {
        IScriptProgram program = await harness.LoadText("@Queued\nfunction Record(entry)\n  Print(\"start {entry}\")\n  Time.Sleep(1Second)\n  Print(\"end {entry}\")\n");
        TaskCompletionSource gate = new();
        harness.Clock.Setup(clock => clock.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(() => new ValueTask(gate.Task));

        Task first = program.CallFunction("Record", CallArguments.Of("a")).AsTask();
        Task second = program.CallFunction("Record", CallArguments.Of("b")).AsTask();
        Assert.Equal(["start a"], harness.Printed);
        gate.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(["start a", "end a", "start b", "end b"], harness.Printed);
    }

    [Fact]
    public async Task AnnotationsAreRecordedAsMetadata()
    {
        IScriptProgram program = await harness.LoadText("/// Searches.\n@Debounced(300Milliseconds)\nfunction Search(query)\n  query\n\n@Exclusive\nfunction Refresh() => 1\n\n@Queued\nfunction Record() => 1\n\nfunction Plain() => 1\n");

        FunctionDefinition search = program.Entry.FindDefinition<FunctionDefinition>("Search")!;
        Assert.Equal("300Milliseconds", search.DebounceDelay!.Describe());
        Assert.Equal("Searches.", search.Documentation);
        Assert.True(program.Entry.FindDefinition<FunctionDefinition>("Refresh")!.IsExclusive);
        Assert.True(program.Entry.FindDefinition<FunctionDefinition>("Record")!.IsQueued);
        FunctionDefinition plain = program.Entry.FindDefinition<FunctionDefinition>("Plain")!;
        Assert.False(plain.IsExclusive || plain.IsQueued);
        Assert.Null(plain.DebounceDelay);
        Assert.Equal(["query"], search.Function.Parameters.Select(parameter => parameter.Name));
    }

    [Fact]
    public async Task AFunctionCanBeCalledThroughAMapEntry()
        => Assert.Equal("5", await harness.Eval("let box = Map(run: x => x + 1)\nbox.run(4)"));

    [Fact]
    public async Task OptionalCallsOnMissingMapFunctionsAreNull()
        => Assert.Equal("null", await harness.Eval("let box = Map()\nbox.run?.(4)"));

    [Fact]
    public async Task CallingThroughAnUnknownMethodIsATypeErrorWithSuggestions()
    {
        ScriptException exception = await harness.Fails("\"abc\".ToUpperCas()");

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("ToUpperCase", exception.Message);
    }

    [Fact]
    public async Task CallbacksOfBuiltInsMayBeScriptFunctionsThatCallMoreFunctions()
        => Assert.Equal("[4, 9]", await harness.Eval("[2, 3].Select(Square)", "function Square(n) => Mul(n, n)\nfunction Mul(a, b) => a * b"));

    [Fact]
    public async Task DumpIsAvailableAsAGlobal()
        => Assert.Equal("\"Map(a: 1)\"", await harness.Eval("Dump(Map(a: 1))"));

    [Fact]
    public async Task TypeOfNamesTypes()
        => Assert.Equal("[\"Integer\", \"String\", \"List\", \"Map\", \"Null\", \"Function\"]", await harness.Eval("[TypeOf(1), TypeOf(\"a\"), TypeOf([]), TypeOf(Map()), TypeOf(null), TypeOf(x => x)]"));

    [Fact]
    public async Task GlobalConversionsWork()
        => Assert.Equal("[12, 1.5, \"7\"]", await harness.Eval("[ToInteger(\"12\"), ToFloat(\"1.5\"), ToString(7)]"));

    [Fact]
    public async Task RepeatedCallsBindTheirOwnArguments()
        => Assert.Equal("[[1, [], 0], [2, [3, 4], 0], [5, [], 6]]", await new ScriptHarness().Eval(
            "[Collect(1), Collect(2, 3, 4), Collect(last: 6, first: 5)]",
            "function Collect(first, ...others, last = 0) => [first, others, last]"));
}
