namespace Markwardt.ControlScript;

/// <summary>
/// A 64-bit IEEE 754 number.
/// </summary>
/// <param name="value">The number.</param>
internal sealed class NumberValue(double value) : ScriptValue
{
    /// <summary>
    /// Formats a float in shortest round-trip form with <c>.0</c> when it is integral.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The text.</returns>
    public static string Format(double value)
    {
        if (double.IsNaN(value))
        {
            return "NaN";
        }

        if (double.IsInfinity(value))
        {
            return value > 0 ? "Infinity" : "-Infinity";
        }

        string text = value.ToString("R", CultureInfo.InvariantCulture);
        return text.AsSpan().IndexOfAny('.', 'E', 'e') < 0 ? text + ".0" : text;
    }

    /// <summary>
    /// Gets the number.
    /// </summary>
    public double Value { get; } = value;

    /// <inheritdoc />
    public override string TypeName => "Number";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other switch
        {
            NumberValue number => number.Value == Value,
            IntegerValue integer => IntegerValue.Equal(integer.Value, Value),
            _ => false,
        };

    /// <inheritdoc />
    public override int ValueHash()
        => Value.GetHashCode();

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append(Format(Value));
}
