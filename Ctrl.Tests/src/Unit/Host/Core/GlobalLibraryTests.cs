namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class GlobalLibraryTests
{
    private readonly CoreFixture fixture = new();

    [Fact]
    public async Task PrintWritesTheValuesAsOneLineThroughTheOutput()
    {
        await fixture.Global("Print", V.S("a"), V.I(1), V.B(true), V.L(V.S("x")), V.Null);
        Assert.Equal(["a 1 true [\"x\"] null"], fixture.Printed);
        await fixture.Global("Print");
        Assert.Equal(string.Empty, fixture.Printed[1]);
    }

    [Fact]
    public async Task DumpTypeOfAndToStringDescribeValues()
    {
        V.Eq(V.S("Map(\n  items: [1, 2],\n  name: \"x\"\n)"), await fixture.Global("Dump", V.M(("items", V.Ints(1, 2)), ("name", V.S("x")))));
        V.Eq(V.S("Integer"), await fixture.Global("TypeOf", V.I(1)));
        V.Eq(V.S("Null"), await fixture.Global("TypeOf", V.Null));
        V.Eq(V.S("1.0"), await fixture.Global("ToString", V.F(1)));
        V.Eq(V.S("text"), await fixture.Global("ToString", V.S("text")));
        V.Eq(V.S("[1, 2]"), await fixture.Global("ToString", V.Ints(1, 2)));
    }

    [Fact]
    public async Task ToIntegerAndToFloatTakeAnOptionalFallback()
    {
        V.Eq(V.I(12), await fixture.Global("ToInteger", V.S("12")));
        V.Eq(V.I(0), await fixture.Global("ToInteger", V.S("abc"), V.I(0)));
        V.Eq(V.Null, await fixture.Global("ToFloat", V.S("abc"), V.Null));
        await V.ThrowsTask("ValueError", async () => await fixture.Global("ToInteger", V.S("abc")));
        V.Eq(V.F(0.5), await fixture.Global("ToFloat", new PercentValue(50)));
    }

    [Fact]
    public async Task RangeBuildsEndExclusiveRangesWithSteps()
    {
        V.Eq(V.Ints(0, 1, 2), ListValue.Of(fixture.Operations.Iterate(await fixture.Global("Range", V.I(3)))));
        V.Eq(V.Ints(1, 4, 7), ListValue.Of(fixture.Operations.Iterate(await fixture.Global("Range", V.I(1), V.I(10), V.I(3)))));
        V.Eq(V.Ints(5, 3, 1), ListValue.Of(fixture.Operations.Iterate(await fixture.Global("Range", V.I(5), V.I(0), V.I(-2)))));
        await V.ThrowsTask("ValueError", async () => await fixture.Global("Range", V.I(0), V.I(5), V.I(0)));
    }

    [Fact]
    public async Task MapCollectsNamedArguments()
    {
        ScriptValue map = await fixture.Call(string.Empty, "Map", new CallArguments { Named = [new("name", V.S("a")), new("count", V.I(2))] });
        V.Eq(V.M(("name", V.S("a")), ("count", V.I(2))), map);
        V.Eq(V.M(), await fixture.Global("Map"));
        await V.ThrowsTask("TypeError", async () => await fixture.Global("Map", V.I(1)));
    }

    [Fact]
    public async Task SetCreatesDistinctItemsFromListsAndRanges()
    {
        SetValue set = (SetValue)await fixture.Global("Set", V.Ints(1, 1, 2));
        Assert.Equal(2, set.Count);
        Assert.Equal(3, ((SetValue)await fixture.Global("Set", new RangeValue(0, 3, false))).Count);
        Assert.Equal(0, ((SetValue)await fixture.Global("Set")).Count);
    }

    [Fact]
    public async Task ErrorCreatesAnErrorValueOfAnyEnumerationKind()
    {
        ErrorValue error = (ErrorValue)await fixture.Global("Error", V.Kind("ValueError"), V.S("bad"), V.I(5));
        Assert.Equal("ValueError", error.Kind.Name);
        Assert.Equal("bad", error.Message);
        V.Eq(V.I(5), error.Data);
        EnumerationType custom = new("SettingsProblem", [new("MissingKey", null)]);
        ErrorValue scripted = (ErrorValue)await fixture.Global("Error", custom.Member("MissingKey"), V.S("Missing key"));
        Assert.Same(custom.Member("MissingKey"), scripted.Kind);
        V.Eq(V.Null, scripted.Data);
        await V.ThrowsTask("TypeError", async () => await fixture.Global("Error", V.S("ValueError"), V.S("x")));
    }

    [Fact]
    public async Task ErrorMembersAreReadable()
    {
        ScriptValue error = await fixture.Global("Error", V.Kind("NotFoundError"), V.S("gone"), V.M(("path", V.S("/x"))));
        V.Eq(V.Kind("NotFoundError"), fixture.Property(error, "Kind"));
        V.Eq(V.S("gone"), fixture.Property(error, "Message"));
        V.Eq(V.M(("path", V.S("/x"))), fixture.Property(error, "Data"));
        V.Eq(V.L(), fixture.Property(error, "StackTrace"));
    }

    [Fact]
    public async Task AssertThrowsAssertionErrorUnlessTheConditionIsTrue()
    {
        V.Eq(V.Null, await fixture.Global("Assert", V.B(true)));
        ScriptException defaultMessage = await V.ThrowsTask("AssertionError", async () => await fixture.Global("Assert", V.B(false)));
        Assert.Equal("Assertion failed", defaultMessage.Message);
        ScriptException custom = await V.ThrowsTask("AssertionError", async () => await fixture.Global("Assert", V.Null, V.S("needs a value")));
        Assert.Equal("needs a value", custom.Message);
        await V.ThrowsTask("TypeError", async () => await fixture.Global("Assert", V.I(1)));
    }

    [Fact]
    public async Task AssertEqualComparesStructurally()
    {
        V.Eq(V.Null, await fixture.Global("AssertEqual", V.L(V.I(1), V.M(("a", V.F(2)))), V.L(V.F(1), V.M(("a", V.I(2))))));
        ScriptException exception = await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertEqual", V.Ints(1, 2, 3), V.Ints(1, 2, 4)));
        Assert.Contains("[2]", exception.Message, StringComparison.Ordinal);
        Assert.Contains("expected: 3", exception.Message, StringComparison.Ordinal);
        Assert.Contains("actual:   4", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AssertEqualDescribesMapAndLengthDifferences()
    {
        ScriptException map = await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertEqual", V.M(("a", V.I(1)), ("b", V.S("x"))), V.M(("a", V.I(1)), ("b", V.S("y")))));
        Assert.Contains(".b", map.Message, StringComparison.Ordinal);
        ScriptException missing = await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertEqual", V.M(("a", V.I(1))), V.M()));
        Assert.Contains(".a", missing.Message, StringComparison.Ordinal);
        ScriptException extra = await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertEqual", V.M(), V.M(("z", V.I(1)))));
        Assert.Contains(".z", extra.Message, StringComparison.Ordinal);
        ScriptException length = await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertEqual", V.Ints(1), V.Ints(1, 2)));
        Assert.Contains("(length)", length.Message, StringComparison.Ordinal);
        ScriptException scalar = await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertEqual", V.I(1), V.S("1")));
        Assert.Contains("expected: 1", scalar.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AssertThrowsChecksTheKindOfTheThrownError()
    {
        FunctionValue throwing = V.Fn(_ => throw ScriptException.IndexError("nope"));
        ScriptValue error = await fixture.Global("AssertThrows", V.Kind("IndexError"), throwing);
        Assert.IsType<ErrorValue>(error);
        await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertThrows", V.Kind("TypeError"), throwing));
        ScriptException none = await V.ThrowsTask("AssertionError", async () => await fixture.Global("AssertThrows", V.Kind("TypeError"), V.Fn(_ => V.Null)));
        Assert.Contains("nothing was thrown", none.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RetryCallsUntilSuccessWaitingBetweenAttempts()
    {
        int calls = 0;
        FunctionValue flaky = V.Fn(_ => ++calls < 3 ? throw ScriptException.NetworkError("down") : V.S("ok"));
        V.Eq(V.S("ok"), await fixture.Global("Retry", flaky));
        Assert.Equal(3, calls);
        fixture.Clock.Verify(clock => clock.Sleep(TimeSpan.FromSeconds(1), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task RetryRethrowsTheLastErrorAfterTheLastAttempt()
    {
        int calls = 0;
        FunctionValue failing = V.Fn(_ => throw ScriptException.NetworkError("down " + ++calls));
        ScriptException exception = await V.ThrowsTask("NetworkError", async () => await fixture.Global("Retry", failing, V.I(2), V.Sec(5)));
        Assert.Equal("down 2", exception.Message);
        fixture.Clock.Verify(clock => clock.Sleep(TimeSpan.FromSeconds(5), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RetryAsksShouldRetryAndNeverRetriesCancellation()
    {
        int calls = 0;
        FunctionValue failing = V.Fn(_ => throw ScriptException.ValueError("bad " + ++calls));
        FunctionValue refuse = V.Fn(items => V.B(items[0] is ErrorValue { Kind.Name: "NetworkError" }));
        await V.ThrowsTask("ValueError", async () => await fixture.Global("Retry", failing, V.I(5), V.Sec(1), refuse));
        Assert.Equal(1, calls);
        int cancelled = 0;
        FunctionValue cancelling = V.Fn(_ => throw ScriptException.CancelledError("stop " + ++cancelled));
        await V.ThrowsTask("CancelledError", async () => await fixture.Global("Retry", cancelling, V.I(5)));
        Assert.Equal(1, cancelled);
    }

    [Fact]
    public async Task RetryAwaitsSuspendingActions()
    {
        int calls = 0;
        FunctionValue action = V.FnTask(async (_, _) =>
        {
            await Task.Yield();
            return ++calls < 2 ? throw ScriptException.TimeoutError("slow") : V.I(7);
        });
        V.Eq(V.I(7), await fixture.Global("Retry", action));
    }

    [Fact]
    public async Task NamedArgumentsAreCheckedForGlobals()
    {
        ScriptException exception = await V.ThrowsTask("TypeError", async () => await fixture.Call(string.Empty, "Assert", new CallArguments { Positional = [V.B(true)], Named = [new("mesage", V.S("x"))] }));
        Assert.Contains("message", exception.Message, StringComparison.Ordinal);
        V.Eq(V.Null, await fixture.Call(string.Empty, "Assert", new CallArguments { Positional = [V.B(true)], Named = [new("message", V.S("x"))] }));
    }
}
