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
}
