namespace Markwardt.ControlScript;

/// <summary>
/// A 64-bit signed integer.
/// </summary>
/// <param name="value">The number.</param>
internal sealed class IntegerValue(long value) : ScriptValue
{
    private static readonly IntegerValue[] small = [.. Enumerable.Range(-128, 1153).Select(number => new IntegerValue(number))];

    /// <summary>
    /// Gets a value for an integer, a shared one for a small number, so that counting does not allocate.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The value.</returns>
    public static IntegerValue Of(long value)
        => value is >= -128 and <= 1024 ? small[value + 128] : new IntegerValue(value);

    /// <summary>
    /// Tests an integer and a float for equality by exact value.
    /// </summary>
    /// <param name="integer">The integer.</param>
    /// <param name="number">The float.</param>
    /// <returns>Whether both denote the same number.</returns>
    public static bool Equal(long integer, double number)
        => number >= -9223372036854775808.0 && number < 9223372036854775808.0 && number == Math.Floor(number) && (long)number == integer;

    /// <summary>
    /// Gets the number.
    /// </summary>
    public long Value { get; } = value;

    /// <inheritdoc />
    public override string TypeName => "Integer";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other switch
        {
            IntegerValue integer => integer.Value == Value,
            NumberValue number => Equal(Value, number.Value),
            _ => false,
        };

    /// <inheritdoc />
    public override int ValueHash()
        => ((double)Value).GetHashCode();

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append(Value.ToString(CultureInfo.InvariantCulture));
}
