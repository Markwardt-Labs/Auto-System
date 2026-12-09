namespace Markwardt.ControlScript;

/// <summary>
/// The base of runtime handles (<c>Process</c>, <c>Task</c>, <c>Instance</c>, <c>Window</c>, ...): created by the runtime and compared by identity.
/// </summary>
internal abstract class HandleValue : ScriptValue
{
    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => ReferenceEquals(this, other);

    /// <inheritdoc />
    public override int ValueHash()
        => RuntimeHelpers.GetHashCode(this);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append('<').Append(TypeName).Append('>');
}
