namespace Markwardt.ControlScript;

/// <summary>
/// The signature of a function type such as <c>Function(Text, Integer) -&gt; Condition</c>: what a caller of the callback passes, and what it returns.
/// </summary>
internal sealed record FunctionSignature
{
    /// <summary>
    /// Gets the types of the arguments a caller passes, in order.
    /// </summary>
    public required IReadOnlyList<ScriptType> Parameters { get; init; }

    /// <summary>
    /// Gets the type of the result, or <see langword="null" /> when the result is not constrained. It guides evaluation and is never checked when the function is called.
    /// </summary>
    public ScriptType? ReturnType { get; init; }

    /// <summary>
    /// Describes the signature as an annotation.
    /// </summary>
    /// <returns>The annotation text.</returns>
    public string Describe()
        => $"Function({string.Join(", ", Parameters.Select(parameter => parameter.Describe()))}){(ReturnType is null ? string.Empty : $" -> {ReturnType.Describe()}")}";

    /// <summary>
    /// Tests whether a function can be called through this signature: it requires no more parameters than the type passes.
    /// </summary>
    /// <param name="callable">The function.</param>
    /// <returns>Whether it can be bound to the type.</returns>
    public bool Accepts(IScriptCallable callable)
        => callable.RequiredArgumentCount <= Parameters.Count;

    /// <summary>
    /// Binds a function to the signature. A function that declares fewer parameters than the type passes, or that needs the parameter types to resolve enumeration shorthand in a call, is wrapped; any other function is returned as it is.
    /// </summary>
    /// <param name="function">A function the signature accepts.</param>
    /// <returns>The value to store.</returns>
    public FunctionValue Bind(FunctionValue function)
    {
        IScriptCallable inner = function.Callable is TypedCallable typed ? typed.Inner : function.Callable;
        if (inner.PositionalCapacity < Parameters.Count || Parameters.Any(parameter => parameter.MentionsEnumeration))
        {
            return new FunctionValue(new TypedCallable(inner, this));
        }

        return ReferenceEquals(inner, function.Callable) ? function : new FunctionValue(inner);
    }
}
