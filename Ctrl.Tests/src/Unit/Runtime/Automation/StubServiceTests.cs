namespace Markwardt.ControlScript.Tests;

public sealed class StubServiceTests
{
    private readonly ScriptHarness harness = new();
    private readonly List<string> real = [];

    private BuiltinFunction Builtin(string owner, string signature, ScriptValue? result = null)
    {
        harness.Registry.Function(owner, signature, "test function", _ =>
        {
            real.Add($"{owner}.{signature}");
            return result ?? new StringValue("real");
        });
        (string name, _) = signature.ParseSignature();
        return harness.Registry.FindFunction(owner, name)!;
    }

    private FunctionValue Value(BuiltinFunction function)
        => new(new BuiltinCallable(function));

    private async Task<(IScriptProgram Program, StubService Service)> Program(string source)
    {
        IScriptProgram program = await harness.LoadText(source);
        return (program, new StubService(() => program.Evaluator));
    }

    private FunctionValue Script(IScriptProgram program, string name)
        => program.FindFunction(name)!;

    private FunctionValue Native(Func<CallArguments, ScriptValue> body)
        => new(new NativeCallable("native", (arguments, _) => ValueTask.FromResult(body(arguments))));

    private async Task<ScriptValue> Call(FunctionValue function, params ScriptValue[] arguments)
        => await function.Callable.Invoke(CallArguments.Of(arguments));

    [Fact]
    public async Task ABuiltinFunctionIsReplaced()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);

        service.Install(Value(function), Native(_ => new StringValue("fake")));

        Assert.Equal("fake", ((StringValue)await Call(Value(function), new StringValue("x"))).Text);
        Assert.Empty(real);
    }

    [Fact]
    public async Task TheRealBuiltinStillRunsWithoutAStub()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");

        Assert.Equal("real", ((StringValue)await Call(Value(function), new StringValue("x"))).Text);
    }

    [Fact]
    public async Task AStubInstalledOnTheFunctionAlsoCatchesLaterLookups()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);
        service.Install(Value(function), Native(_ => new StringValue("fake")));

        FunctionValue again = Value(harness.Registry.FindFunction("Net", "Get")!);

        Assert.Equal("fake", ((StringValue)await Call(again, new StringValue("x"))).Text);
    }

    [Fact]
    public async Task ABuiltinStubMayDeclareFewerParameters()
    {
        BuiltinFunction function = Builtin("Net", "Get(address, timeout = 5Seconds)");
        (IScriptProgram program, StubService service) = await Program("function Fake() => \"cheap\"\n");

        service.Install(Value(function), Script(program, "Fake"));

        Assert.Equal("cheap", ((StringValue)await Call(Value(function), new StringValue("x"))).Text);
    }

    [Fact]
    public async Task AStubWithMoreParametersThanTheBuiltinIsRejected()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        (IScriptProgram program, StubService service) = await Program("function Fake(a, b) => 1\n");

        ScriptException failure = Assert.Throws<ScriptException>(() => service.Install(Value(function), Script(program, "Fake")));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
        Assert.Contains("fewer", failure.Message);
    }

    [Fact]
    public async Task AStubMayTakeAsManyParametersAsTheBuiltin()
    {
        BuiltinFunction function = Builtin("Net", "Get(address, timeout = 5Seconds)");
        (IScriptProgram program, StubService service) = await Program("function Fake(a, b) => \"ok\"\n");

        service.Install(Value(function), Script(program, "Fake"));

        Assert.Equal("ok", ((StringValue)await Call(Value(function), new StringValue("x"))).Text);
    }

    [Fact]
    public async Task AnyNumberOfParametersIsAcceptedWhenTheTargetCollectsTheRest()
    {
        BuiltinFunction function = Builtin("Net", "Join(first, ...rest)");
        (IScriptProgram program, StubService service) = await Program("function Fake(a, b, c, d) => \"ok\"\n");

        service.Install(Value(function), Script(program, "Fake"));

        Assert.Equal("ok", ((StringValue)await Call(Value(function), new IntegerValue(1), new IntegerValue(2), new IntegerValue(3), new IntegerValue(4))).Text);
    }

    [Fact]
    public async Task CallsToListsTheArgumentsWithDefaultsFilledIn()
    {
        BuiltinFunction function = Builtin("Net", "Get(address, retries = 3)");
        StubService service = new(() => null);
        service.Install(Value(function), Native(_ => NullValue.Instance));
        await Call(Value(function), new StringValue("a"));

        ListValue calls = service.CallsTo(Value(function));

        Assert.Single(calls.Items);
        ListValue arguments = (ListValue)calls.Items[0];
        Assert.Equal("a", ((StringValue)arguments.Items[0]).Text);
        Assert.Equal(3, ((IntegerValue)arguments.Items[1]).Value);
    }

    [Fact]
    public async Task NamedAndPositionalCallsLookTheSame()
    {
        BuiltinFunction function = Builtin("Net", "Get(address, retries = 3)");
        StubService service = new(() => null);
        service.Install(Value(function), Native(_ => NullValue.Instance));
        await Call(Value(function), new StringValue("a"), new IntegerValue(5));
        await function.Invoke(null, new CallArguments { Positional = [new StringValue("a")], Named = [new("retries", new IntegerValue(5))] });

        ListValue calls = service.CallsTo(Value(function));

        Assert.True(calls.Items[0].ValueEquals(calls.Items[1]));
    }

    [Fact]
    public void CallsToOfAFunctionThatIsNotStubbedFails()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);

        ScriptException failure = Assert.Throws<ScriptException>(() => service.CallsTo(Value(function)));

        Assert.Equal("ValueError", failure.Error.Kind.Name);
        Assert.Contains("Net.Get", failure.Message);
    }

    [Fact]
    public async Task CallsToIsEmptyBeforeTheFirstCall()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);
        service.Install(Value(function), Native(_ => NullValue.Instance));

        Assert.Empty(service.CallsTo(Value(function)).Items);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task StubbingAgainKeepsTheRecordedCallsAndUsesTheNewReplacement()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);
        service.Install(Value(function), Native(_ => new StringValue("one")));
        await Call(Value(function), new StringValue("a"));
        service.Install(Value(function), Native(_ => new StringValue("two")));

        ScriptValue result = await Call(Value(function), new StringValue("b"));

        Assert.Equal("two", ((StringValue)result).Text);
        Assert.Equal(2, service.CallsTo(Value(function)).Items.Count);
    }

    [Fact]
    public async Task ResetRemovesEveryStub()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);
        service.Install(Value(function), Native(_ => new StringValue("fake")));

        service.Reset();

        Assert.Equal("real", ((StringValue)await Call(Value(function), new StringValue("x"))).Text);
        Assert.Throws<ScriptException>(() => service.CallsTo(Value(function)));
    }

    [Fact]
    public async Task AScriptFunctionIsReplaced()
    {
        (IScriptProgram program, StubService service) = await Program("function Slow(x) => \"slow\"\nfunction Fast(x) => \"fast\"\nfunction Main() => Slow(1)\n");

        service.Install(Script(program, "Slow"), Script(program, "Fast"));

        Assert.Equal("fast", ((StringValue)await program.CallFunction("Main", CallArguments.Empty)).Text);
    }

    [Fact]
    public async Task AScriptFunctionStubMayDeclareFewerParameters()
    {
        (IScriptProgram program, StubService service) = await Program("function Slow(x, y) => \"slow\"\nfunction Fast() => \"fast\"\nfunction Main() => Slow(1, 2)\n");

        service.Install(Script(program, "Slow"), Script(program, "Fast"));

        Assert.Equal("fast", ((StringValue)await program.CallFunction("Main", CallArguments.Empty)).Text);
    }

    [Fact]
    public async Task AScriptFunctionStubWithMoreParametersIsRejected()
    {
        (IScriptProgram program, StubService service) = await Program("function Slow(x) => \"slow\"\nfunction Fast(x, y) => \"fast\"\n");

        ScriptException failure = Assert.Throws<ScriptException>(() => service.Install(Script(program, "Slow"), Script(program, "Fast")));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ScriptFunctionDefaultsAreEvaluatedForCallsTo()
    {
        (IScriptProgram program, StubService service) = await Program("function Slow(x, y = x + 10, z = \"z\") => 0\nfunction Main() => Slow(1)\n");
        service.Install(Script(program, "Slow"), Native(_ => NullValue.Instance));

        await program.CallFunction("Main", CallArguments.Empty);

        ListValue arguments = (ListValue)service.CallsTo(Script(program, "Slow")).Items[0];
        Assert.Equal("z", ((StringValue)arguments.Items[2]).Text);
        Assert.Equal(11, ((IntegerValue)arguments.Items[1]).Value);
        Assert.Equal(3, arguments.Count);
    }

    [Fact]
    public async Task ScriptFunctionCallsRecordArgumentsInParameterOrder()
    {
        (IScriptProgram program, StubService service) = await Program("function Slow(a, b) => 0\nfunction Main() => Slow(b: 2, a: 1)\n");
        service.Install(Script(program, "Slow"), Native(_ => NullValue.Instance));

        await program.CallFunction("Main", CallArguments.Empty);

        ListValue arguments = (ListValue)service.CallsTo(Script(program, "Slow")).Items[0];
        Assert.Equal([1L, 2L], arguments.Items.Select(item => ((IntegerValue)item).Value));
    }

    [Fact]
    public async Task AScriptStubIsRemovedByReset()
    {
        (IScriptProgram program, StubService service) = await Program("function Slow() => \"slow\"\nfunction Fast() => \"fast\"\nfunction Main() => Slow()\n");
        service.Install(Script(program, "Slow"), Script(program, "Fast"));

        service.Reset();

        Assert.Equal("slow", ((StringValue)await program.CallFunction("Main", CallArguments.Empty)).Text);
    }

    [Fact]
    public void InstallRejectsAReplacementThatIsNotAFunction()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);

        ScriptException failure = Assert.Throws<ScriptException>(() => service.Install(Value(function), new IntegerValue(1)));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
        Assert.Contains("replacement", failure.Message);
    }

    [Fact]
    public void InstallRejectsATargetThatIsNotAFunction()
    {
        StubService service = new(() => null);

        ScriptException failure = Assert.Throws<ScriptException>(() => service.Install(new IntegerValue(1), Native(_ => NullValue.Instance)));

        Assert.Equal("TypeError", failure.Error.Kind.Name);
    }

    [Fact]
    public void InstallRejectsAMethodTarget()
    {
        harness.Registry.Method("Widget", "Poke()", "A method.", _ => NullValue.Instance);
        BuiltinFunction method = harness.Registry.FindMethod("Widget", "Poke")!;
        StubService service = new(() => null);

        Assert.Throws<ScriptException>(() => service.Install(new FunctionValue(new BuiltinCallable(method)), Native(_ => NullValue.Instance)));
    }

    [Fact]
    public void InstallRejectsANativeCallableTarget()
    {
        StubService service = new(() => null);

        ScriptException failure = Assert.Throws<ScriptException>(() => service.Install(Native(_ => NullValue.Instance), Native(_ => NullValue.Instance)));

        Assert.Contains("built-in", failure.Message);
    }

    [Fact]
    public void CallsToRejectsAValueThatIsNotAFunction()
    {
        StubService service = new(() => null);

        Assert.Throws<ScriptException>(() => service.CallsTo(new IntegerValue(1)));
    }

    [Fact]
    public async Task StubsOfDifferentFunctionsAreIndependent()
    {
        BuiltinFunction first = Builtin("Net", "Get(address)");
        BuiltinFunction second = Builtin("Net", "Post(address)");
        StubService service = new(() => null);
        service.Install(Value(first), Native(_ => new StringValue("one")));
        service.Install(Value(second), Native(_ => new StringValue("two")));
        await Call(Value(first), new StringValue("a"));

        Assert.Single(service.CallsTo(Value(first)).Items);
        Assert.Empty(service.CallsTo(Value(second)).Items);
    }

    [Fact]
    public async Task TheReplacementReceivesTheCallsEvenThroughReferencesTakenBeforeTheStub()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        FunctionValue early = Value(function);
        StubService service = new(() => null);
        service.Install(Value(function), Native(_ => new StringValue("fake")));

        Assert.Equal("fake", ((StringValue)await Call(early, new StringValue("x"))).Text);
    }

    [Fact]
    public async Task ErrorsFromTheReplacementReachTheCaller()
    {
        BuiltinFunction function = Builtin("Net", "Get(address)");
        StubService service = new(() => null);
        service.Install(Value(function), new FunctionValue(new NativeCallable("boom", (_, _) => throw ScriptException.NetworkError("Offline"))));

        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await Call(Value(function), new StringValue("x")));

        Assert.Equal("Offline", failure.Message);
        Assert.Single(service.CallsTo(Value(function)).Items);
    }
}
