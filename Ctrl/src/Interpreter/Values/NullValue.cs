namespace Markwardt.ControlScript;

/// <summary>
/// The absence of a value.
/// </summary>
internal sealed class NullValue : ScriptValue
{
    /// <summary>
    /// The only null value.
    /// </summary>
    public static readonly NullValue Instance = new();

    private NullValue()
    {
    }

    /// <inheritdoc />
    public override string TypeName => "Null";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is NullValue;

    /// <inheritdoc />
    public override int ValueHash()
        => 0;

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append("null");
}
