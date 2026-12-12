namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A state cell that records every assignment.
/// </summary>
/// <param name="name">The state name.</param>
/// <param name="initial">The initial value.</param>
internal sealed class FakeStateCell(string name, ScriptValue initial) : IStateCell
{
    public string Name { get; } = name;

    public ScriptValue Value { get; private set; } = initial;

    public List<ScriptValue> Assignments { get; } = [];

    public void Assign(ScriptValue value)
    {
        Value = value;
        Assignments.Add(value);
    }

    public Slot ReadSlot()
        => Slot.From(Value);

    public void AssignSlot(Slot value)
        => Assign(value.Value!);
}
