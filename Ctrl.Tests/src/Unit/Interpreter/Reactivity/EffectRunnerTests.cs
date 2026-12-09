namespace Markwardt.ControlScript.Tests;

public sealed class EffectRunnerTests
{
    private long Int(IStateCell cell)
        => ((IntegerValue)cell.Value).Value;

    [Fact]
    public async Task EffectRunsOnceAtStartAndThenOnDependencyChange()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        IDisposable effect = h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"count={Int(count)}");
            return ValueTask.CompletedTask;
        });

        await h.Settle();
        Assert.Equal(["count=0"], h.Log);

        await h.Run(() => count.Assign(1L));
        await h.Settle();
        Assert.Equal(["count=0", "count=1"], h.Log);
        effect.Dispose();
    }

    [Fact]
    public async Task ThreeWritesInOneSliceRunTheEffectOnce()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        IEffectRunner effect = (IEffectRunner)h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"count={Int(count)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() =>
        {
            count.Assign(1L);
            count.Assign(2L);
            count.Assign(3L);
        });
        await h.Settle();

        Assert.Equal(["count=0", "count=3"], h.Log);
        Assert.Equal(2, effect.RunCount);
    }

    [Fact]
    public async Task WritesInDifferentSlicesRunTheEffectForEachSlice()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"count={Int(count)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => count.Assign(1L));
        await h.Run(() => count.Assign(2L));
        await h.Settle();

        Assert.Equal("count=0", h.Log[0]);
        Assert.Equal("count=2", h.Log[^1]);
    }

    [Fact]
    public async Task EffectOnlyDependsOnWhatItReadBeforeTheFirstSuspension()
    {
        await using SchedulerHarness h = new();
        IStateCell before = h.Graph.CreateState("before", 0L);
        IStateCell after = h.Graph.CreateState("after", 0L);
        Gate gate = new();
        IEffectRunner effect = (IEffectRunner)h.Graph.CreateEffect("watch", async () =>
        {
            long first = Int(before);
            await gate.Wait();
            long second = Int(after);
            h.Note($"before={first} after={second}");
        });
        await h.Settle();
        await h.Run(gate.Open);
        await h.Settle();
        Assert.Equal(["before=0 after=0"], h.Log);

        await h.Run(() => after.Assign(5L));
        await h.Settle();
        Assert.Equal(1, effect.RunCount);

        await h.Run(() => before.Assign(1L));
        await h.Settle();
        Assert.Equal(2, effect.RunCount);
        Assert.Equal(["before=0 after=0", "before=1 after=5"], h.Log);
    }

    [Fact]
    public async Task CleanupRunsBeforeTheNextRunAndOnDispose()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        IDisposable effect = h.Graph.CreateEffect("watch", () =>
        {
            long value = Int(count);
            h.Note($"run {value}");
            h.Graph.OnCleanup(() =>
            {
                h.Note($"cleanup {value}");
                return ValueTask.CompletedTask;
            });
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => count.Assign(1L));
        await h.Settle();
        await h.Run(() => count.Assign(2L));
        await h.Settle();
        await h.Run(effect.Dispose);
        await h.Settle();

        Assert.Equal(["run 0", "cleanup 0", "run 1", "cleanup 1", "run 2", "cleanup 2"], h.Log);
    }

    [Fact]
    public async Task CleanupsRunInReverseOrderOfRegistration()
    {
        await using SchedulerHarness h = new();
        IDisposable effect = h.Graph.CreateEffect("watch", () =>
        {
            h.Graph.OnCleanup(() =>
            {
                h.Note("first");
                return ValueTask.CompletedTask;
            });
            h.Graph.OnCleanup(() =>
            {
                h.Note("second");
                return ValueTask.CompletedTask;
            });
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(effect.Dispose);
        await h.Settle();

        Assert.Equal(["second", "first"], h.Log);
    }

    [Fact]
    public async Task DisposedEffectNoLongerRuns()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        IDisposable effect = h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"count={Int(count)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(effect.Dispose);
        await h.Run(() => count.Assign(1L));
        await h.Settle();

        Assert.Equal(["count=0"], h.Log);
    }

    [Fact]
    public async Task OnCleanupOutsideAnEffectThrowsValueError()
    {
        await using SchedulerHarness h = new();

        ScriptException error = Assert.Throws<ScriptException>(() => h.Graph.OnCleanup(() => ValueTask.CompletedTask));

        Assert.Equal("ValueError", error.Error.Kind.Name);
    }

    [Fact]
    public async Task EffectUntrackedReadsDoNotTrigger()
    {
        await using SchedulerHarness h = new();
        IStateCell tracked = h.Graph.CreateState("tracked", 0L);
        IStateCell hidden = h.Graph.CreateState("hidden", 0L);
        h.Graph.CreateEffect("watch", () =>
        {
            long secret = ((IntegerValue)h.Graph.Untrack(() => hidden.Value)).Value;
            h.Note($"tracked={Int(tracked)} hidden={secret}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => hidden.Assign(1L));
        await h.Settle();
        Assert.Single(h.Log);

        await h.Run(() => tracked.Assign(1L));
        await h.Settle();
        Assert.Equal(["tracked=0 hidden=0", "tracked=1 hidden=1"], h.Log);
    }

    [Fact]
    public async Task EffectThatReadsThenAssignsTheSameStateFailsWithCycleError()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        h.Graph.CreateEffect("loop", () =>
        {
            count.Assign(new IntegerValue(Int(count) + 1));
            return ValueTask.CompletedTask;
        });

        await h.Settle();

        TaskFailure failure = Assert.Single(h.Failures);
        ScriptException error = Assert.IsType<ScriptException>(failure.Error);
        Assert.Equal("CycleError", error.Error.Kind.Name);
        Assert.Contains("count", error.Message);
        Assert.Equal(0, Int(count));
    }

    [Fact]
    public async Task EffectThatChangesADerivedItReadsFailsWithCycleErrorInsteadOfLooping()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        IDerivedCell doubled = h.Graph.CreateDerived("doubled", () => new IntegerValue(Int(count) * 2));
        IEffectRunner effect = (IEffectRunner)h.Graph.CreateEffect("loop", () =>
        {
            long before = ((IntegerValue)doubled.Value).Value;
            count.Assign(new IntegerValue(before + 1));
            return ValueTask.CompletedTask;
        });

        await h.Settle();

        Assert.Equal(1, effect.RunCount);
        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("CycleError", Assert.IsType<ScriptException>(failure.Error).Error.Kind.Name);
    }

    [Fact]
    public async Task EffectsThatTriggerEachOtherForeverAreStoppedWithCycleError()
    {
        await using SchedulerHarness h = new();
        IStateCell ping = h.Graph.CreateState("ping", 0L);
        IStateCell pong = h.Graph.CreateState("pong", 0L);
        h.Graph.CreateEffect("pinger", () =>
        {
            pong.Assign(new IntegerValue(Int(ping) + 1));
            return ValueTask.CompletedTask;
        });
        h.Graph.CreateEffect("ponger", () =>
        {
            ping.Assign(new IntegerValue(Int(pong) + 1));
            return ValueTask.CompletedTask;
        });

        await h.Settle();

        Assert.Contains(h.Failures, failure => failure.Error is ScriptException { Error.Kind.Name: "CycleError" });
    }

    [Fact]
    public async Task EffectsCanFeedEachOtherAcrossRoundsOfOneFlush()
    {
        await using SchedulerHarness h = new();
        IStateCell input = h.Graph.CreateState("input", 1L);
        IStateCell output = h.Graph.CreateState("output", 0L);
        h.Graph.CreateEffect("copy", () =>
        {
            output.Assign(new IntegerValue(Int(input) * 10));
            return ValueTask.CompletedTask;
        });
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"output={Int(output)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => input.Assign(2L));
        await h.Settle();

        Assert.Equal("output=20", h.Log[^1]);
        Assert.Empty(h.Failures);
    }

    [Fact]
    public async Task ErrorInAnEffectRunIsReportedAndTheNextRunProceeds()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        h.Graph.CreateEffect("fragile", () =>
        {
            long value = Int(count);
            h.Note($"run {value}");
            return value == 1 ? throw ScriptException.UserError("broken") : ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => count.Assign(1L));
        await h.Settle();
        await h.Run(() => count.Assign(2L));
        await h.Settle();

        Assert.Equal(["run 0", "run 1", "run 2"], h.Log);
        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("effect fragile", failure.Name);
    }

    [Fact]
    public async Task RerunCancelsThePreviousRunThatIsStillSuspended()
    {
        await using SchedulerHarness h = new();
        IStateCell query = h.Graph.CreateState("query", 0L);
        h.Graph.CreateEffect("search", async () =>
        {
            long value = Int(query);
            try
            {
                await h.Sleep(100, h.Scheduler.CurrentToken);
                h.Note($"finished {value}");
            }
            catch (OperationCanceledException)
            {
                h.Note($"cancelled {value}");
                throw;
            }
        });
        await h.Settle();

        await h.Run(() => query.Assign(1L));
        await h.Settle();
        await h.Advance(TimeSpan.FromMilliseconds(100));
        await h.Settle();

        Assert.Equal(["cancelled 0", "finished 1"], h.Log);
        Assert.Empty(h.Failures);
    }

    [Fact]
    public async Task EffectRunsAfterTheSliceThatCreatedIt()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 7L);

        await h.Run(() =>
        {
            h.Graph.CreateEffect("watch", () =>
            {
                h.Note($"count={Int(count)}");
                return ValueTask.CompletedTask;
            });
            h.Note("created");
        });
        await h.Settle();

        Assert.Equal(["created", "count=7"], h.Log);
    }
}
