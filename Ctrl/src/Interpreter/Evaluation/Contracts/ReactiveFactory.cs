namespace Markwardt.ControlScript;

/// <summary>
/// Creates reactive cells and effects. Implemented by the reactivity layer.
/// </summary>
internal interface IReactiveFactory
{
    /// <summary>
    /// Creates a state cell.
    /// </summary>
    /// <param name="name">The state name.</param>
    /// <param name="initial">The initial value.</param>
    /// <returns>The cell.</returns>
    IStateCell CreateState(string name, ScriptValue initial);

    /// <summary>
    /// Creates a derived cell.
    /// </summary>
    /// <param name="name">The derived name.</param>
    /// <param name="compute">Computes the value; runs inside a tracking context.</param>
    /// <returns>The cell.</returns>
    IDerivedCell CreateDerived(string name, Func<ScriptValue> compute);

    /// <summary>
    /// Creates a derived cell whose value is computed and held in a slot, so an integer, a number or a condition is never boxed.
    /// </summary>
    /// <param name="name">The derived name.</param>
    /// <param name="compute">Computes the value; runs inside a tracking context.</param>
    /// <returns>The cell.</returns>
    IDerivedCell CreateDerivedSlot(string name, Func<Slot> compute);

    /// <summary>
    /// Creates an effect that runs once and again whenever a dependency read during its synchronous part changes.
    /// </summary>
    /// <param name="name">The effect name, or <see langword="null" />.</param>
    /// <param name="body">The effect body.</param>
    /// <returns>A handle that stops and tears down the effect.</returns>
    IDisposable CreateEffect(string? name, Func<ValueTask> body);

    /// <summary>
    /// Runs an action without recording dependencies.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The value the action returned.</returns>
    ScriptValue Untrack(Func<ScriptValue> action);

    /// <summary>
    /// Registers a cleanup that runs before the next run of the current effect and when its owner is destroyed.
    /// </summary>
    /// <param name="cleanup">The cleanup.</param>
    void OnCleanup(Func<ValueTask> cleanup);
}
