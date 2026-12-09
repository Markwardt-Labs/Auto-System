namespace Markwardt.ControlScript.Tests;

public sealed class EntityFunctionsTests
{
    private readonly IEntityFunctions functions = new EntityFunctions();

    [Fact]
    public async Task ASynchronousActionRunsWhenCalled()
    {
        int calls = 0;
        FunctionValue function = functions.Create("Do", () => calls++);
        Assert.Equal(0, calls);
        ScriptValue result = await function.Callable.Invoke(CallArguments.Empty);
        Assert.Equal(1, calls);
        Assert.IsType<NullValue>(result);
        Assert.Equal("Do", function.Callable.Name);
    }

    [Fact]
    public async Task AnAsynchronousActionIsAwaited()
    {
        bool done = false;
        FunctionValue function = functions.Create("Do", async (CancellationToken _) =>
        {
            await Task.Delay(10);
            done = true;
        });
        await function.Callable.Invoke(CallArguments.Empty);
        Assert.True(done);
    }

    [Fact]
    public async Task TheTokenReachesTheAction()
    {
        CancellationToken seen = default;
        FunctionValue function = functions.Create("Do", (CancellationToken token) =>
        {
            seen = token;
            return ValueTask.CompletedTask;
        });
        using CancellationTokenSource source = new();
        await function.Callable.Invoke(CallArguments.Empty, source.Token);
        Assert.Equal(source.Token, seen);
    }
}
