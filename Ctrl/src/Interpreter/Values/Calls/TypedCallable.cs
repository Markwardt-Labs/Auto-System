namespace Markwardt.ControlScript;

/// <summary>
/// A function bound to a function type: calls pass what the type says, arguments beyond what the function declares are dropped, and the parameter types guide the evaluation of the arguments. It equals the function it wraps.
/// </summary>
/// <param name="inner">The function.</param>
/// <param name="signature">The function type it was bound to.</param>
internal sealed class TypedCallable(IScriptCallable inner, FunctionSignature signature) : IScriptCallable
{
    /// <summary>
    /// Gets the wrapped function.
    /// </summary>
    public IScriptCallable Inner { get; } = inner;

    /// <summary>
    /// Gets the function type.
    /// </summary>
    public FunctionSignature Signature { get; } = signature;

    /// <inheritdoc />
    public string Name => Inner.Name;

    /// <inheritdoc />
    public ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
        => Inner.Invoke(arguments.Positional.Count <= Signature.Parameters.Count ? arguments with { TrimExcess = true } : arguments, cancellation);
}
