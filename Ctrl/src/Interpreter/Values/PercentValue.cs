namespace Markwardt.ControlScript;

/// <summary>
/// A ratio written <c>50%</c>; in arithmetic it acts as its <see cref="Ratio"/>.
/// </summary>
/// <param name="value">The number of percent, so 50 for <c>50%</c>.</param>
internal sealed class PercentValue(double value) : ScriptValue
{
    /// <summary>
    /// Gets the number of percent.
    /// </summary>
    public double Value { get; } = value;

    /// <summary>
    /// Gets the ratio, so 0.5 for <c>50%</c>.
    /// </summary>
    public double Ratio => Value / 100;

    /// <inheritdoc />
    public override string TypeName => "Percent";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is PercentValue percent && percent.Value == Value;

    /// <inheritdoc />
    public override int ValueHash()
        => Value.GetHashCode();

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append(Value.ToString("R", CultureInfo.InvariantCulture)).Append('%');
}
