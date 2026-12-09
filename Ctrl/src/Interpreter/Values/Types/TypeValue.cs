namespace Markwardt.ControlScript;

/// <summary>
/// The base of declared types that are also values: enumerations and records. Compared by identity.
/// </summary>
internal abstract class TypeValue : ScriptValue
{
    /// <summary>
    /// Gets the declared name.
    /// </summary>
    public abstract string Name { get; }

    /// <summary>
    /// Reads a member of the type itself, such as an enumeration member or <c>FromMap</c>.
    /// </summary>
    /// <param name="name">The member name.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ScriptException">The type has no such member.</exception>
    public abstract ScriptValue GetMember(string name);

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => ReferenceEquals(this, other);

    /// <inheritdoc />
    public override int ValueHash()
        => RuntimeHelpers.GetHashCode(this);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append('<').Append(TypeName).Append(' ').Append(Name).Append('>');
}
