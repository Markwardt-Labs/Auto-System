namespace Markwardt.ControlScript;

/// <summary>
/// Executes the body of a script function with already matched arguments.
/// </summary>
internal interface IFunctionRunner
{
    /// <summary>
    /// Runs a function: declares its parameters (evaluating defaults left to right for the missing ones), runs the body and checks the result against the declared return type.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="values">One entry per parameter; <see langword="null" /> means the caller gave nothing and the default applies.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    ValueTask<ScriptValue> Run(ScriptFunction function, ScriptValue?[] values, CancellationToken cancellation = default);

    /// <summary>
    /// Runs a function for a callback with up to two arguments held in slots, so that an integer, a number or a condition goes in and out without being boxed.
    /// </summary>
    /// <param name="function">The function, which takes no rest parameter and at least <paramref name="count"/> arguments.</param>
    /// <param name="first">The first argument, used when <paramref name="count"/> is at least one.</param>
    /// <param name="second">The second argument, used when <paramref name="count"/> is two.</param>
    /// <param name="count">How many arguments are passed, no more than the function has parameters.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    ValueTask<Slot> Run(ScriptFunction function, Slot first, Slot second, int count, CancellationToken cancellation = default);
}
