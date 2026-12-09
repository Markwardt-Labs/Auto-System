namespace Markwardt.ControlScript;

/// <summary>
/// A function value: a named function, lambda or built-in, compared by identity.
/// </summary>
/// <param name="callable">The implementation.</param>
internal sealed class FunctionValue(IScriptCallable callable) : ScriptValue
{
    /// <summary>
    /// Gets the implementation.
    /// </summary>
    public IScriptCallable Callable { get; } = callable;

    /// <inheritdoc />
    public override string TypeName => "Function";

    private IScriptCallable Identity => Callable is TypedCallable typed ? typed.Inner : Callable;

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is FunctionValue function && (ReferenceEquals(function, this) || ReferenceEquals(function.Identity, Identity));

    /// <inheritdoc />
    public override int ValueHash()
        => RuntimeHelpers.GetHashCode(Identity);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append("<Function ").Append(Callable.Name).Append('>');
}
