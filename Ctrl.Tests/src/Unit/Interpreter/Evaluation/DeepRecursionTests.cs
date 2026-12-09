namespace Markwardt.ControlScript.Tests;

[Collection("Serial")]
[Trait("Category", "Slow")]
public sealed class DeepRecursionTests
{
    [Fact]
    public async Task TheCallDepthLimitIs10000OnTheInstanceThread()
    {
        ScriptHarness local = new();
        IScriptProgram program = await local.LoadText("function Count(n) => if n == 0 then 0 else 1 + Count(n - 1)\n");
        await using SchedulerHarness h = new();

        TaskHandle within = h.Start(async _ => await program.CallFunction("Count", CallArguments.Of(9_500)));
        TaskHandle beyond = h.Start(async _ => await program.CallFunction("Count", CallArguments.Of(10_500)));
        ScriptValue result = await h.Await(within);
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(beyond));

        Assert.Equal(9_500, ((IntegerValue)result).Value);
        Assert.Equal("StackError", exception.Error.Kind.Name);
        Assert.Contains("10000", exception.Message);
        Assert.Equal(10_000, program.Evaluator.MaximumCallDepth);
    }

    [Theory]
    [InlineData("record Chain\n  Next: Chain = Chain()\n\nfunction Run() => Chain()\n")]
    [InlineData("record Chain\n  Next: Chain? = Step()\n\nfunction Step() => Chain()\n\nfunction Run() => Chain()\n")]
    public async Task ARecordWhoseDefaultCreatesItselfFailsPromptly(string source)
    {
        ScriptHarness local = new();
        IScriptProgram program = await local.LoadText(source);
        await using SchedulerHarness h = new();

        TaskHandle run = h.Start(async _ => await program.CallFunction("Run", CallArguments.Of()));
        Task<ScriptException> failing = Assert.ThrowsAsync<ScriptException>(async () => await h.Await(run));

        Assert.Same(failing, await Task.WhenAny(failing, Task.Delay(TimeSpan.FromSeconds(60))));
        ScriptException exception = await failing;
        Assert.Equal("StackError", exception.Error.Kind.Name);
        Assert.NotEmpty(exception.Error.StackTrace.Items);
    }

    [Fact]
    public async Task AnErrorFromDeepInTheScriptKeepsItsKindMessageAndScriptTrace()
    {
        ScriptHarness local = new();
        IScriptProgram program = await local.LoadText("function Sink(n) => if n == 0 then Boom() else 1 + Sink(n - 1)\n\nfunction Boom()\n  throw \"deep failure\"\n");
        await using SchedulerHarness h = new();

        TaskHandle run = h.Start(async _ => await program.CallFunction("Sink", CallArguments.Of(500)));
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await h.Await(run));

        Assert.Equal("UserError", exception.Error.Kind.Name);
        Assert.Contains("deep failure", exception.Message);
        Assert.True(exception.Error.StackTrace.Items.Count > 500);
    }
}
