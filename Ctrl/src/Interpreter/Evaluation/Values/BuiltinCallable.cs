namespace Markwardt.ControlScript;

/// <summary>
/// A registry function (optionally bound to a receiver) as a callable that remembers its metadata, so the evaluator can resolve <c>.Member</c> shorthands from its parameter types.
/// </summary>
/// <param name="function">The built-in function.</param>
/// <param name="receiver">The receiver of a method, or <see langword="null" />.</param>
internal sealed class BuiltinCallable(BuiltinFunction function, ScriptValue? receiver = null) : IScriptCallable
{
    /// <summary>
    /// Gets the built-in function.
    /// </summary>
    public BuiltinFunction Function { get; } = function;

    /// <inheritdoc />
    public string Name => Function.QualifiedName;

    /// <inheritdoc />
    public ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
        => Function.Invoke(receiver, arguments, cancellation);
}
