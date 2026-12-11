namespace Markwardt.ControlScript.Tests;

public sealed class BindingTests
{
    private long Int(ScriptValue value)
        => ((IntegerValue)value).Value;

    [Fact]
    public async Task InitialValueIsReadFromTheBindingAndNotAppliedAgain()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 3L);
        List<long> applied = [];

        IBinding binding = h.Graph.CreateBinding("label.Text", () => new IntegerValue(Int(count.Value) * 2), value => applied.Add(Int(value)));
        await h.Settle();

        Assert.Equal(6, Int(binding.Value));
        Assert.Empty(applied);
    }

    [Fact]
    public async Task BindingAppliesOncePerBatchWithTheFinalValue()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        List<long> applied = [];
        h.Graph.CreateBinding("label.Text", () => count.Value, value => applied.Add(Int(value)));

        await h.Run(() =>
        {
            count.Assign(1L);
            count.Assign(2L);
            count.Assign(3L);
        });
        await h.Settle();

        Assert.Equal([3L], applied);
    }

    [Fact]
    public async Task BindingDoesNotApplyWhenTheValueIsUnchanged()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 1L);
        List<bool> applied = [];
        h.Graph.CreateBinding("button.Enabled", () => ConditionValue.Of(Int(count.Value) > 0), value => applied.Add(((ConditionValue)value).Value));

        await h.Run(() => count.Assign(2L));
        await h.Settle();
        await h.Run(() => count.Assign(0L));
        await h.Settle();

        Assert.Equal([false], applied);
    }

    [Fact]
    public async Task BindingAppliesWhenAContainerItReadsIsMutated()
    {
        await using SchedulerHarness h = new();
        ListValue list = new();
        IStateCell items = h.Graph.CreateState("items", list);
        List<long> lengths = [];
        h.Graph.CreateBinding("list.Count", () => new IntegerValue(((ListValue)items.Value).Count), value => lengths.Add(Int(value)));

        await h.Run(() => list.Add(new IntegerValue(1)));
        await h.Settle();
        await h.Run(() => list.Add(new IntegerValue(2)));
        await h.Settle();

        Assert.Equal([1L, 2L], lengths);
    }

    [Fact]
    public async Task BindingErrorReachesTheFailureCallbackAndRecovers()
    {
        await using SchedulerHarness h = new();
        IStateCell divisor = h.Graph.CreateState("divisor", 1L);
        List<long> applied = [];
        List<Exception> failures = [];
        IBinding binding = h.Graph.CreateBinding(
            "label.Text",
            () => Int(divisor.Value) == 0 ? throw ScriptException.ArithmeticError("Division by zero") : new IntegerValue(100 / Int(divisor.Value)),
            value => applied.Add(Int(value)),
            failures.Add);

        await h.Run(() => divisor.Assign(0L));
        await h.Settle();
        await h.Run(() => divisor.Assign(5L));
        await h.Settle();

        Assert.Equal("ArithmeticError", Assert.IsType<ScriptException>(Assert.Single(failures)).Error.Kind.Name);
        Assert.Equal([20L], applied);
        Assert.Equal(20, Int(binding.Value));
    }

    [Fact]
    public async Task InitialErrorIsThrownByValueNotByCreation()
    {
        await using SchedulerHarness h = new();

        IBinding binding = h.Graph.CreateBinding("label.Text", () => throw ScriptException.UserError("bad"), _ => { });

        Assert.Equal("UserError", Assert.Throws<ScriptException>(() => binding.Value).Error.Kind.Name);
        await h.Settle();
    }

    [Fact]
    public async Task DisposedBindingStopsApplying()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        List<long> applied = [];
        IBinding binding = h.Graph.CreateBinding("label.Text", () => count.Value, value => applied.Add(Int(value)));

        await h.Run(() => count.Assign(1L));
        await h.Settle();
        binding.Dispose();
        await h.Run(() => count.Assign(2L));
        await h.Settle();

        Assert.Equal([1L], applied);
    }

    [Fact]
    public async Task BindingsApplyBeforeEffectsInTheSameBatch()
    {
        await using SchedulerHarness h = new();
        IStateCell count = h.Graph.CreateState("count", 0L);
        h.Graph.CreateEffect("watch", () =>
        {
            h.Note($"effect {Int(count.Value)}");
            return ValueTask.CompletedTask;
        });
        h.Graph.CreateBinding("label.Text", () => count.Value, value => h.Note($"binding {Int(value)}"));
        await h.Settle();
        h.Log.Clear();

        await h.Run(() => count.Assign(1L));
        await h.Settle();

        Assert.Equal(["binding 1", "effect 1"], h.Log);
    }

    [Fact]
    public async Task BindingThatAssignsStateIsReportedAsAnError()
    {
        await using SchedulerHarness h = new();
        IStateCell source = h.Graph.CreateState("source", 0L);
        IStateCell target = h.Graph.CreateState("target", 0L);
        List<Exception> failures = [];
        h.Graph.CreateBinding(
            "label.Text",
            () =>
            {
                long value = Int(source.Value);
                if (value > 0)
                {
                    target.Assign(new IntegerValue(value));
                }

                return new IntegerValue(value);
            },
            _ => { },
            failures.Add);

        await h.Run(() => source.Assign(1L));
        await h.Settle();

        Assert.Equal("ValueError", Assert.IsType<ScriptException>(Assert.Single(failures)).Error.Kind.Name);
        Assert.Equal(0, Int(target.Value));
    }
}
