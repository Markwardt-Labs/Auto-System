namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A derived cell that recomputes on every read.
/// </summary>
/// <param name="name">The derived name.</param>
/// <param name="compute">Computes the value.</param>
internal sealed class FakeDerivedCell(string name, Func<ScriptValue> compute) : IDerivedCell
{
    public string Name { get; } = name;

    public ScriptValue Value => compute();

    public Slot ReadSlot()
        => Slot.From(compute());
}
