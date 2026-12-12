namespace Markwardt.ControlScript.Tests;

public sealed class StateCellTests
{
    private long Int(IStateCell cell)
        => ((IntegerValue)cell.Value).Value;

    [Fact]
    public async Task SlotsAreReadAndAssignedWithoutBoxingAndEqualOnesAreIgnored()
    {
        await using SchedulerHarness h = new();
        StateCell cell = new(h.Graph, "count", new IntegerValue(1));
        long before = cell.Version;

        await h.Run(() => cell.AssignSlot(Slot.FromInteger(1)));
        Assert.Equal(before, cell.Version);

        await h.Run(() => cell.AssignSlot(Slot.FromInteger(2)));
        await h.Run(() => cell.AssignSlot(Slot.FromNumber(2)));

        Assert.Equal(before + 2, cell.Version);
        Assert.True(cell.ReadSlot().IsNumber);
        Assert.Equal(new NumberValue(2), cell.Value);
    }

    [Fact]
    public async Task EqualPrimitiveAssignmentDoesNotNotify()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 1L);
        IDisposable effect = h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"count={Int(count)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => count.Assign(1L));
        await h.Settle();
        await h.Run(() => count.Assign(2L));
        await h.Settle();
        await h.Run(() => count.Assign(2L));
        await h.Settle();

        Assert.Equal(["count=1", "count=2"], h.Log);
        effect.Dispose();
    }

    [Fact]
    public async Task IntegerAndFloatWithEqualValueAreDifferentAssignments()
    {
        await using SchedulerHarness h = new();
        StateCell cell = new(h.Graph, "number", new IntegerValue(1));
        long before = cell.Version;

        await h.Run(() => cell.Assign(new NumberValue(1.0)));

        Assert.Equal(before + 1, cell.Version);
        Assert.IsType<NumberValue>(cell.Value);
    }

    [Fact]
    public async Task AssigningTheSameListAlwaysNotifies()
    {
        await using SchedulerHarness h = new();
        ListValue list = new();
        StateCell cell = new(h.Graph, "items", list);
        long before = cell.Version;

        await h.Run(() => cell.Assign(list));

        Assert.Equal(before + 1, cell.Version);
    }

    [Fact]
    public async Task ChangedEventIsRaisedForAssignmentsAndMutationsButNotForRestore()
    {
        await using SchedulerHarness h = new();
        ListValue list = new();
        StateCell cell = new(h.Graph, "items", list);
        int raised = 0;
        cell.Changed += _ => raised++;

        await h.Run(() => cell.Assign(new TextValue("text")));
        await h.Run(() => cell.Restore(new TextValue("restored")));
        Assert.Equal("restored", ((TextValue)cell.Value).Text);
        await h.Run(() => cell.Assign(list));
        await h.Run(() => list.Add(new IntegerValue(1)));

        Assert.Equal(3, raised);
    }

    [Fact]
    public async Task RestoreNotifiesDependentsEvenThoughItDoesNotRaiseChanged()
    {
        await using SchedulerHarness h = new();
        StateCell cell = new(h.Graph, "volume", new IntegerValue(1));
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"volume={Int(cell)}");
            return ValueTask.CompletedTask;
        });
        await h.Settle();

        await h.Run(() => cell.Restore(new IntegerValue(9)));
        await h.Settle();

        Assert.Equal(["volume=1", "volume=9"], h.Log);
    }

    [Fact]
    public async Task AssignmentInsideADeriveThrowsValueError()
    {
        await using SchedulerHarness h = new();
        IStateCell target = h.Graph.CreateState("target", 0L);
        IDerivedCell bad = h.Graph.CreateDerived("bad", () =>
        {
            target.Assign(1L);
            return NullValue.Instance;
        });

        ScriptException error = await h.Run(() => Assert.Throws<ScriptException>(() => bad.Value));

        Assert.Equal("ValueError", error.Error.Kind.Name);
        Assert.Equal(0, Int(target));
    }
}
