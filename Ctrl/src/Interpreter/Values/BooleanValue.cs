namespace Markwardt.ControlScript;

/// <summary>
/// A <c>true</c> or <c>false</c> value.
/// </summary>
internal sealed class BooleanValue : ScriptValue
{
    /// <summary>
    /// The <c>true</c> value.
    /// </summary>
    public static readonly BooleanValue True = new(true);

    /// <summary>
    /// The <c>false</c> value.
    /// </summary>
    public static readonly BooleanValue False = new(false);

    /// <summary>
    /// Gets the shared value for a boolean.
    /// </summary>
    /// <param name="value">The boolean.</param>
    /// <returns><see cref="True"/> or <see cref="False"/>.</returns>
    public static BooleanValue Of(bool value)
        => value ? True : False;

    private BooleanValue(bool value)
        => Value = value;

    /// <summary>
    /// Gets the boolean.
    /// </summary>
    public bool Value { get; }

    /// <inheritdoc />
    public override string TypeName => "Boolean";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is BooleanValue boolean && boolean.Value == Value;

    /// <inheritdoc />
    public override int ValueHash()
        => Value ? 1 : 2;

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append(Value ? "true" : "false");
}
