namespace Markwardt.ControlScript;

/// <summary>
/// A cached computed value that recomputes when the cells it read change.
/// </summary>
internal interface IDerivedCell
{
    /// <summary>
    /// Gets the name of the derived value.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the current value, recomputing it first when a dependency changed.
    /// </summary>
    ScriptValue Value { get; }

    /// <summary>
    /// Gets the current value without boxing an integer, a number or a condition, recomputing it first when a dependency changed.
    /// </summary>
    /// <returns>The value.</returns>
    Slot ReadSlot();
}
