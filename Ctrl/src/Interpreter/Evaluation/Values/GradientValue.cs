namespace Markwardt.ControlScript;

/// <summary>
/// A linear gradient created by <c>LinearGradient</c>; an opaque value the GUI layer reads.
/// </summary>
/// <param name="angle">The angle in degrees.</param>
/// <param name="stops">The stops, positions from 0 to 1.</param>
internal sealed class GradientValue(double angle, IReadOnlyList<KeyValuePair<double, ColorValue>> stops) : ScriptValue
{
    /// <summary>
    /// Gets the angle in degrees.
    /// </summary>
    public double Angle { get; } = angle;

    /// <summary>
    /// Gets the stops in order.
    /// </summary>
    public IReadOnlyList<KeyValuePair<double, ColorValue>> Stops { get; } = stops;

    /// <inheritdoc />
    public override string TypeName => "Gradient";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is GradientValue gradient && gradient.Angle == Angle && gradient.Stops.Count == Stops.Count && gradient.Stops.Zip(Stops).All(pair => pair.First.Key == pair.Second.Key && pair.First.Value.ValueEquals(pair.Second.Value));

    /// <inheritdoc />
    public override int ValueHash()
        => HashCode.Combine(Angle, Stops.Count);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append("<Gradient ").Append(NumberValue.Format(Angle)).Append(" degrees, ").Append(Stops.Count).Append(" stops>");
}
