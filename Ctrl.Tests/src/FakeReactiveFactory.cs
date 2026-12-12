namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A trivial reactive factory for interpreter tests: states are plain cells that count assignments, derived values recompute on every read and effects run once when created.
/// </summary>
internal sealed class FakeReactiveFactory : IReactiveFactory
{
    public Dictionary<string, IStateCell> States { get; } = [];

    public List<string?> EffectNames { get; } = [];

    public int DisposedEffects { get; private set; }

    public int Untracked { get; private set; }

    public List<Func<ValueTask>> Cleanups { get; } = [];

    public IReadOnlyList<ScriptValue> AssignmentsOf(string name)
        => ((FakeStateCell)States[name]).Assignments;

    public IStateCell CreateState(string name, ScriptValue initial)
        => States[name] = new FakeStateCell(name, initial);

    public IDerivedCell CreateDerived(string name, Func<ScriptValue> compute)
        => new FakeDerivedCell(name, compute);

    public IDerivedCell CreateDerivedSlot(string name, Func<Slot> compute)
        => new FakeDerivedCell(name, () => compute().Value!);

    public IDisposable CreateEffect(string? name, Func<ValueTask> body)
    {
        EffectNames.Add(name);
        body().AsTask().GetAwaiter().GetResult();
        return new FakeEffectHandle(() => DisposedEffects++);
    }

    public ScriptValue Untrack(Func<ScriptValue> action)
    {
        Untracked++;
        return action();
    }

    public void OnCleanup(Func<ValueTask> cleanup)
        => Cleanups.Add(cleanup);
}
