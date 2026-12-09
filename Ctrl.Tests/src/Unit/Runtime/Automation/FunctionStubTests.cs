namespace Markwardt.ControlScript.Tests;

public sealed class FunctionStubTests
{
    private readonly List<CallArguments> received = [];

    private IScriptCallable Replacement(ScriptValue? result = null)
        => new NativeCallable("replacement", (arguments, _) =>
        {
            received.Add(arguments);
            return ValueTask.FromResult(result ?? NullValue.Instance);
        });

    private StubParameter[] Parameters(params string[] names)
        => [.. names.Select(name => new StubParameter { Name = name })];

    [Fact]
    public async Task InvokeForwardsTheArgumentsAndReturnsTheResult()
    {
        FunctionStub stub = new(Replacement(new StringValue("answer")), Parameters("a", "b"));

        ScriptValue result = await stub.Invoke([new IntegerValue(1), new IntegerValue(2)]);

        Assert.Equal("answer", ((StringValue)result).Text);
        Assert.Equal([1L, 2L], received[0].Positional.Select(value => ((IntegerValue)value).Value));
    }

    [Fact]
    public async Task InvokeRecordsEveryCallInOrder()
    {
        FunctionStub stub = new(Replacement(), Parameters("a"));

        await stub.Invoke([new IntegerValue(1)]);
        await stub.Invoke([new IntegerValue(2)]);
        await stub.Invoke([new IntegerValue(3)]);

        Assert.Equal(3, stub.Calls.Count);
        Assert.Equal([1L, 2L, 3L], stub.Calls.Select(call => ((IntegerValue)call.Items[0]).Value));
    }

    [Fact]
    public async Task CallsStartEmpty()
    {
        FunctionStub stub = new(Replacement(), Parameters("a"));

        Assert.Empty(stub.Calls);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task ArgumentsLeftOutBecomeNullWhenNoDefaultsAreEvaluated()
    {
        FunctionStub stub = new(Replacement(), Parameters("a", "b"));

        await stub.Invoke([new IntegerValue(1), null]);

        Assert.IsType<NullValue>(stub.Calls[0].Items[1]);
    }

    [Fact]
    public async Task DefaultsAreEvaluatedForArgumentsLeftOut()
    {
        FunctionStub stub = new(Replacement(), Parameters("a", "b"), (index, _, _) => ValueTask.FromResult<ScriptValue?>(new IntegerValue(100 + index)));

        await stub.Invoke([new IntegerValue(1), null]);

        Assert.Equal(101, ((IntegerValue)stub.Calls[0].Items[1]).Value);
    }

    [Fact]
    public async Task DefaultsAreNotEvaluatedForProvidedArguments()
    {
        int evaluated = 0;
        FunctionStub stub = new(Replacement(), Parameters("a"), (_, _, _) =>
        {
            evaluated++;
            return ValueTask.FromResult<ScriptValue?>(null);
        });

        await stub.Invoke([new IntegerValue(1)]);

        Assert.Equal(0, evaluated);
    }

    [Fact]
    public async Task RestParametersAreFlattenedIntoPositionalArguments()
    {
        FunctionStub stub = new(Replacement(), [new StubParameter { Name = "first" }, new StubParameter { Name = "rest", IsRest = true }]);

        await stub.Invoke([new IntegerValue(1), ListValue.Of([new IntegerValue(2), new IntegerValue(3)])]);

        Assert.Equal(3, received[0].Positional.Count);
        Assert.Equal(3, stub.Calls[0].Count);
    }

    [Fact]
    public async Task AnEmptyRestParameterAddsNothing()
    {
        FunctionStub stub = new(Replacement(), [new StubParameter { Name = "first" }, new StubParameter { Name = "rest", IsRest = true }]);

        await stub.Invoke([new IntegerValue(1), new ListValue()]);

        Assert.Single(received[0].Positional);
    }

    [Fact]
    public async Task NamedCollectorsAreSkipped()
    {
        FunctionStub stub = new(Replacement(), [new StubParameter { Name = "a" }, new StubParameter { Name = "options", IsCollector = true }]);

        await stub.Invoke([new IntegerValue(1), NullValue.Instance]);

        Assert.Single(received[0].Positional);
    }

    [Fact]
    public async Task TheReplacementIsCalledWithTrimmedArguments()
    {
        FunctionStub stub = new(Replacement(), Parameters("a", "b"));

        await stub.Invoke([new IntegerValue(1), new IntegerValue(2)]);

        Assert.True(received[0].TrimExcess);
    }

    [Fact]
    public async Task ReplaceSwapsTheAnsweringFunctionButKeepsTheCalls()
    {
        FunctionStub stub = new(Replacement(new StringValue("old")), Parameters("a"));
        await stub.Invoke([new IntegerValue(1)]);
        stub.Replace(Replacement(new StringValue("new")));

        ScriptValue result = await stub.Invoke([new IntegerValue(2)]);

        Assert.Equal("new", ((StringValue)result).Text);
        Assert.Equal(2, stub.Calls.Count);
    }

    [Fact]
    public async Task ErrorsThrownByTheReplacementPropagateButTheCallIsRecorded()
    {
        FunctionStub stub = new(new NativeCallable("throws", (_, _) => throw ScriptException.NetworkError("offline")), Parameters("a"));

        await Assert.ThrowsAsync<ScriptException>(async () => await stub.Invoke([new IntegerValue(1)]));

        Assert.Single(stub.Calls);
    }

    [Fact]
    public async Task CancellationReachesTheReplacement()
    {
        CancellationToken seen = default;
        FunctionStub stub = new(new NativeCallable("r", (_, token) =>
        {
            seen = token;
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }), Parameters());
        using CancellationTokenSource source = new();

        await stub.Invoke([], source.Token);

        Assert.Equal(source.Token, seen);
    }

    [Fact]
    public async Task CallsReturnsASnapshot()
    {
        FunctionStub stub = new(Replacement(), Parameters("a"));
        await stub.Invoke([new IntegerValue(1)]);
        IReadOnlyList<ListValue> before = stub.Calls;

        await stub.Invoke([new IntegerValue(2)]);

        Assert.Single(before);
        Assert.Equal(2, stub.Calls.Count);
    }

    [Fact]
    public async Task ParametersBeyondTheGivenArgumentsAreFilledAsNull()
    {
        FunctionStub stub = new(Replacement(), Parameters("a", "b", "c"));

        await stub.Invoke([new IntegerValue(1)]);

        Assert.Equal(3, stub.Calls[0].Count);
        Assert.IsType<NullValue>(stub.Calls[0].Items[2]);
    }
}
