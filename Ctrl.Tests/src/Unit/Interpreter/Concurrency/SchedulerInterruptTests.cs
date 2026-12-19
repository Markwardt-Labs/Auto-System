namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class SchedulerInterruptTests
{
    private Task<ScriptValue> Spin(InstanceScheduler scheduler)
        => scheduler.Start(token =>
        {
            while (!scheduler.Flag.IsRaised)
            {
                Thread.Sleep(1);
            }

            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }).Wait().AsTask();

    [Fact]
    public async Task ASliceThatRunsTooLongIsInterruptedAndTheNextOneIsNot()
    {
        await using InstanceScheduler scheduler = new();
        int interruptions = 0;
        using (scheduler.Supervise(TimeSpan.FromMilliseconds(100), () => Interlocked.Increment(ref interruptions)))
        {
            await Spin(scheduler).WaitAsync(TimeSpan.FromSeconds(10));
            for (int attempt = 0; attempt < 100 && Volatile.Read(ref interruptions) == 0; attempt++)
            {
                await Task.Delay(20);
            }
        }

        Assert.Equal(1, interruptions);
        Assert.False(await scheduler.Run(() => scheduler.Flag.IsRaised));
    }

    [Fact]
    public async Task ShutdownReachesASliceThatNeverEnds()
    {
        InstanceScheduler scheduler = new();
        Task<ScriptValue> spinning = Spin(scheduler);

        await scheduler.Shutdown(TimeSpan.FromMilliseconds(200)).AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        await Task.WhenAny(spinning, Task.Delay(TimeSpan.FromSeconds(10)));

        Assert.True(spinning.IsCompleted);
        await scheduler.DisposeAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALoopEndsOnAnInterruptWhetherCompiledOrNot(bool compiles)
    {
        ScriptHarness harness = new();
        Switch interrupt = new();
        harness.Source.Add("/app/Main.ctrl", "function Main()\n  let n = 0\n  while true\n    n += 1\n");
        IScriptProgram program = await harness.Loader.Load("/app/Main.ctrl", harness.Options() with { Compiles = compiles, Interrupt = interrupt });
        await program.Initialize();

        Task run = Task.Run(async () => await program.CallFunction("Main", CallArguments.Of([])));
        await Task.Delay(100);
        interrupt.Flag.IsRaised = true;
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await run.WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Equal("CancelledError", failure.Error.Kind.Name);
    }

    private sealed class Switch : IExecutionInterrupt
    {
        public InterruptFlag Flag { get; } = new();
    }
}
