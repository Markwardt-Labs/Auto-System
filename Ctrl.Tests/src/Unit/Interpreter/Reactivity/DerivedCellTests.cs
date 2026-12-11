namespace Markwardt.ControlScript.Tests;

public sealed class DerivedCellTests
{
    private long Int(ScriptValue value)
        => ((IntegerValue)value).Value;

    [Fact]
    public async Task DerivedValueIsLazyAndCached()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 2L);
        int computations = 0;
        IDerivedCell doubled = h.Graph.CreateDerived("doubled", () =>
        {
            computations++;
            return new IntegerValue(Int(count.Value) * 2);
        });

        Assert.Equal(0, computations);
        Assert.Equal(4, Int(doubled.Value));
        Assert.Equal(4, Int(doubled.Value));
        Assert.Equal(1, computations);

        await h.Run(() => count.Assign(5L));
        Assert.Equal(1, computations);
        Assert.Equal(10, Int(doubled.Value));
        Assert.Equal(2, computations);
    }

    [Fact]
    public async Task DerivedChainsPropagate()
    {
        await using SchedulerHarness h = new();
        IStateCell a = h.Graph.CreateState("a", 1L);
        IDerivedCell b = h.Graph.CreateDerived("b", () => new IntegerValue(Int(a.Value) + 1));
        IDerivedCell c = h.Graph.CreateDerived("c", () => new IntegerValue(Int(b.Value) * 10));
        IDerivedCell d = h.Graph.CreateDerived("d", () => new IntegerValue(Int(c.Value) + Int(a.Value)));

        Assert.Equal(21, Int(d.Value));
        await h.Run(() => a.Assign(2L));

        Assert.Equal(32, Int(d.Value));
    }

    [Fact]
    public async Task EffectDoesNotRerunWhenADerivedValueRecomputesToTheSameResult()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 1L);
        IDerivedCell isBig = h.Graph.CreateDerived("isBig", () => ConditionValue.Of(Int(count.Value) > 10));
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"big={isBig.Value.ToText()}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => count.Assign(2L));
        await h.Settle();
        await h.Run(() => count.Assign(50L));
        await h.Settle();
        await h.Run(() => count.Assign(60L));
        await h.Settle();

        Assert.Equal(["big=false", "big=true"], h.Log);
    }

    [Fact]
    public async Task DiamondDependenciesAreGlitchFree()
    {
        await using SchedulerHarness h = new();
        IStateCell source = h.Graph.CreateState("source", 1L);
        IDerivedCell left = h.Graph.CreateDerived("left", () => new IntegerValue(Int(source.Value) + 1));
        IDerivedCell right = h.Graph.CreateDerived("right", () => new IntegerValue(Int(source.Value) * 2));
        IDerivedCell sum = h.Graph.CreateDerived("sum", () => new IntegerValue(Int(left.Value) + Int(right.Value)));
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"sum={Int(sum.Value)} left={Int(left.Value)} right={Int(right.Value)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => source.Assign(2L));
        await h.Settle();
        await h.Run(() => source.Assign(3L));
        await h.Settle();

        Assert.Equal(["sum=4 left=2 right=2", "sum=7 left=3 right=4", "sum=10 left=4 right=6"], h.Log);
    }

    [Fact]
    public async Task CycleThrowsCycleErrorNamingTheDerivedValues()
    {
        await using SchedulerHarness h = new();
        IDerivedCell? first = null;
        IDerivedCell? second = null;
        first = h.Graph.CreateDerived("first", () => second!.Value);
        second = h.Graph.CreateDerived("second", () => first.Value);

        ScriptException error = await h.Run(() => Assert.Throws<ScriptException>(() => first.Value));

        Assert.Equal("CycleError", error.Error.Kind.Name);
        Assert.Contains("first", error.Message);
        Assert.Contains("second", error.Message);
    }

    [Fact]
    public async Task SelfReferencingDerivedThrowsCycleError()
    {
        await using SchedulerHarness h = new();
        IDerivedCell? self = null;
        self = h.Graph.CreateDerived("self", () => self!.Value);

        ScriptException error = await h.Run(() => Assert.Throws<ScriptException>(() => self.Value));

        Assert.Equal("CycleError", error.Error.Kind.Name);
        Assert.Contains("self", error.Message);
    }

    [Fact]
    public async Task ErrorIsCachedAndRecoversWhenADependencyChanges()
    {
        await using SchedulerHarness h = new();
        IStateCell divisor = h.Graph.CreateState("divisor", 0L);
        int computations = 0;
        IDerivedCell quotient = h.Graph.CreateDerived("quotient", () =>
        {
            computations++;
            long value = Int(divisor.Value);
            return value == 0 ? throw ScriptException.ArithmeticError("Division by zero") : new IntegerValue(100 / value);
        });

        Assert.Equal("ArithmeticError", Assert.Throws<ScriptException>(() => quotient.Value).Error.Kind.Name);
        Assert.Throws<ScriptException>(() => quotient.Value);
        Assert.Equal(1, computations);

        await h.Run(() => divisor.Assign(4L));

        Assert.Equal(25, Int(quotient.Value));
    }

    [Fact]
    public async Task SuspendingOrStartingTasksInsideADeriveIsRejected()
    {
        await using SchedulerHarness h = new();
        IDerivedCell suspends = h.Graph.CreateDerived("suspends", () =>
        {
            h.Graph.EnsureMaySuspend("Time.Sleep");
            return NullValue.Instance;
        });
        IDerivedCell starts = h.Graph.CreateDerived("starts", () =>
        {
            h.Graph.EnsureMayMutate("Task.Start");
            return NullValue.Instance;
        });

        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => suspends.Value).Error.Kind.Name);
        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => starts.Value).Error.Kind.Name);
        h.Graph.EnsureMaySuspend("Time.Sleep");
        Assert.False(h.Graph.IsPure);
    }

    [Fact]
    public async Task UntrackReadsWithoutRecordingDependencies()
    {
        await using SchedulerHarness h = new();
        IStateCell tracked = h.Graph.CreateState("tracked", 1L);
        IStateCell hidden = h.Graph.CreateState("hidden", 1L);
        IDerivedCell mixed = h.Graph.CreateDerived("mixed", () => new IntegerValue(Int(tracked.Value) + Int(h.Graph.Untrack(() => hidden.Value))));
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"mixed={Int(mixed.Value)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => hidden.Assign(10L));
        await h.Settle();
        Assert.Equal(["mixed=2"], h.Log);

        await h.Run(() => tracked.Assign(2L));
        await h.Settle();
        Assert.Equal(["mixed=2", "mixed=12"], h.Log);
    }

    [Fact]
    public async Task UntrackInsideADeriveStillForbidsAssignment()
    {
        await using SchedulerHarness h = new();
        IStateCell target = h.Graph.CreateState("target", 0L);
        IDerivedCell bad = h.Graph.CreateDerived("bad", () => h.Graph.Untrack(() =>
        {
            target.Assign(5L);
            return NullValue.Instance;
        }));

        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => bad.Value).Error.Kind.Name);
    }
}
