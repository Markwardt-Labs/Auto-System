namespace Markwardt.ControlScript.Tests;

public sealed class ContainerTrackingTests
{
    private readonly RecordType pointType = new("Point", [new RecordField { Name = "X", Type = ScriptType.Any }, new RecordField { Name = "Y", Type = ScriptType.Any }]);

    [Fact]
    public async Task ListMutationNotifiesTheOwningState()
    {
        await using SchedulerHarness h = new();
        ListValue list = new();
        IStateCell items = h.Graph.CreateState("items", list);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = items.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => list.Add(new IntegerValue(1)));
        await h.Settle();
        await h.Run(() => list.RemoveAt(0));
        await h.Settle();

        Assert.Equal(3, runs);
    }

    [Fact]
    public async Task MapMutationNotifiesTheOwningState()
    {
        await using SchedulerHarness h = new();
        MapValue map = new();
        IStateCell state = h.Graph.CreateState("settings", map);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = state.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => map.Set("theme", new TextValue("dark")));
        await h.Settle();

        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task RecordFieldAssignmentNotifiesTheOwningState()
    {
        await using SchedulerHarness h = new();
        RecordValue point = new(pointType, [new IntegerValue(1), new IntegerValue(2)]);
        IStateCell state = h.Graph.CreateState("point", point);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = state.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => point.Set("X", new IntegerValue(10)));
        await h.Settle();

        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task NestedContainerMutationNotifiesTheOutermostState()
    {
        await using SchedulerHarness h = new();
        MapValue inner = new();
        ListValue outer = ListValue.Of([inner]);
        IStateCell state = h.Graph.CreateState("todos", outer);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = state.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => inner.Set("done", ConditionValue.Of(true)));
        await h.Settle();

        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task ContainerAddedLaterIsTrackedWhenMutatedAfterwards()
    {
        await using SchedulerHarness h = new();
        ListValue outer = new();
        MapValue added = new();
        IStateCell state = h.Graph.CreateState("todos", outer);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = state.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => outer.Add(added));
        await h.Settle();
        await h.Run(() => added.Set("done", ConditionValue.Of(true)));
        await h.Settle();

        Assert.Equal(3, runs);
    }

    [Fact]
    public async Task ContainerAddedAndMutatedInTheSameSliceIsStillSeenByADeriveInBetween()
    {
        await using SchedulerHarness h = new();
        ListValue outer = new();
        MapValue added = new();
        IStateCell state = h.Graph.CreateState("todos", outer);
        IDerivedCell doneCount = h.Graph.CreateDerived("doneCount", () => new IntegerValue(((ListValue)state.Value).Items.OfType<MapValue>().Count(map => map.Get("done") is ConditionValue { Value: true })));

        long observed = await h.Run(() =>
        {
            outer.Add(added);
            long first = ((IntegerValue)doneCount.Value).Value;
            added.Set("done", ConditionValue.Of(true));
            long second = ((IntegerValue)doneCount.Value).Value;
            return (first * 10) + second;
        });

        Assert.Equal(1, observed);
    }

    [Fact]
    public async Task RemovedContainerNoLongerNotifies()
    {
        await using SchedulerHarness h = new();
        MapValue child = new();
        ListValue outer = ListValue.Of([child]);
        IStateCell state = h.Graph.CreateState("todos", outer);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = state.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => outer.RemoveAt(0));
        await h.Settle();
        Assert.Equal(2, runs);

        await h.Run(() => child.Set("late", new IntegerValue(1)));
        await h.Settle();
        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task ReassigningAStateReleasesTheOldContainer()
    {
        await using SchedulerHarness h = new();
        ListValue first = new();
        ListValue second = new();
        IStateCell state = h.Graph.CreateState("items", first);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = state.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => state.Assign(second));
        await h.Settle();
        await h.Run(() => first.Add(new IntegerValue(1)));
        await h.Settle();
        Assert.Equal(2, runs);

        await h.Run(() => second.Add(new IntegerValue(1)));
        await h.Settle();
        Assert.Equal(3, runs);
    }

    [Fact]
    public async Task ContainerSharedByTwoStatesNotifiesBoth()
    {
        await using SchedulerHarness h = new();
        ListValue shared = new();
        IStateCell left = h.Graph.CreateState("left", shared);
        IStateCell right = h.Graph.CreateState("right", ListValue.Of([shared]));
        int leftRuns = 0;
        int rightRuns = 0;
        h.Graph.CreateEffect("left", () =>
        {
            _ = left.Value;
            leftRuns++;
            return ValueTask.CompletedTask;
        });
        h.Graph.CreateEffect("right", () =>
        {
            _ = right.Value;
            rightRuns++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => shared.Add(new IntegerValue(1)));
        await h.Settle();

        Assert.Equal(2, leftRuns);
        Assert.Equal(2, rightRuns);
    }

    [Fact]
    public async Task ContainerReachedByTwoPathsStaysOwnedUntilBothAreGone()
    {
        await using SchedulerHarness h = new();
        MapValue shared = new();
        ListValue outer = ListValue.Of([shared, ListValue.Of([shared])]);
        IStateCell state = h.Graph.CreateState("data", outer);
        int runs = 0;
        h.Graph.CreateEffect("watch", () =>
        {
            _ = state.Value;
            runs++;
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => outer.RemoveAt(0));
        await h.Settle();
        await h.Run(() => shared.Set("key", new IntegerValue(1)));
        await h.Settle();

        Assert.Equal(3, runs);
    }

    [Fact]
    public async Task ContainerMutationInsideABindingThrowsValueError()
    {
        await using SchedulerHarness h = new();
        ListValue list = new();
        IStateCell state = h.Graph.CreateState("items", list);
        IDerivedCell bad = h.Graph.CreateDerived("bad", () =>
        {
            ((ListValue)state.Value).Add(new IntegerValue(1));
            return NullValue.Instance;
        });

        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => bad.Value).Error.Kind.Name);
        await h.Settle();
    }

    [Fact]
    public async Task EffectThatMutatesAContainerItReadsFailsWithCycleError()
    {
        await using SchedulerHarness h = new();
        ListValue list = new();
        IStateCell state = h.Graph.CreateState("items", list);
        h.Graph.CreateEffect("grow", () =>
        {
            ((ListValue)state.Value).Add(new IntegerValue(1));
            return ValueTask.CompletedTask;
        });

        await h.Settle();

        TaskFailure failure = Assert.Single(h.Failures);
        Assert.Equal("CycleError", Assert.IsType<ScriptException>(failure.Error).Error.Kind.Name);
        Assert.Equal(1, list.Count);
    }
}
