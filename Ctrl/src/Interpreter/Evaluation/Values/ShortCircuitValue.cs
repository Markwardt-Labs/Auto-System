namespace Markwardt.ControlScript;

/// <summary>
/// Marks that an optional access (<c>?.</c>, <c>?[</c> or <c>?.(</c>) met <c>null</c>, so the rest of the access chain is skipped. It never escapes the evaluator: the end of the chain turns it into <c>null</c>.
/// </summary>
internal sealed class ShortCircuitValue : ScriptValue
{
    /// <summary>
    /// The only instance.
    /// </summary>
    public static readonly ShortCircuitValue Instance = new();

    /// <inheritdoc />
    public override string TypeName => "Null";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is ShortCircuitValue or NullValue;

    /// <inheritdoc />
    public override int ValueHash()
        => 0;

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append("null");
}
