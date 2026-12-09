namespace Markwardt.ControlScript;

/// <summary>
/// A mutable reactive cell holding a script value. Reading <see cref="Value"/> inside a tracking context records a dependency.
/// </summary>
internal interface IStateCell
{
    /// <summary>
    /// Gets the name of the state.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the current value, recording a dependency when read inside a tracking context.
    /// </summary>
    ScriptValue Value { get; }

    /// <summary>
    /// Replaces the value and marks the dependents dirty.
    /// </summary>
    /// <param name="value">The new value.</param>
    void Assign(ScriptValue value);
}
