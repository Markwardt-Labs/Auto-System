namespace Markwardt.ControlScript;

/// <summary>
/// A length of time with nanosecond resolution.
/// </summary>
/// <param name="nanoseconds">The length in nanoseconds.</param>
internal sealed class DurationValue(long nanoseconds) : ScriptValue
{
    /// <summary>
    /// The nanoseconds in each unit, keyed by lowercase singular name.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, long> UnitNanoseconds = new Dictionary<string, long>
    {
        ["millisecond"] = 1_000_000L,
        ["second"] = 1_000_000_000L,
        ["minute"] = 60_000_000_000L,
        ["hour"] = 3_600_000_000_000L,
        ["day"] = 86_400_000_000_000L,
    };

    /// <summary>
    /// Creates a duration from an amount of a unit.
    /// </summary>
    /// <param name="amount">The amount.</param>
    /// <param name="unit">A unit name, singular or plural, in any case.</param>
    /// <returns>The duration, or <see langword="null" /> for an unknown unit.</returns>
    /// <exception cref="ScriptException">The duration does not fit.</exception>
    public static DurationValue? FromUnit(double amount, string unit)
    {
        string name = unit.ToLowerInvariant();
        name = name.EndsWith('s') ? name[..^1] : name;
        if (!UnitNanoseconds.TryGetValue(name, out long factor))
        {
            return null;
        }

        return FromNanoseconds(amount * factor);
    }

    /// <summary>
    /// Creates a duration from a possibly fractional number of nanoseconds.
    /// </summary>
    /// <param name="nanoseconds">The nanoseconds.</param>
    /// <returns>The duration.</returns>
    /// <exception cref="ScriptException">The duration does not fit.</exception>
    public static DurationValue FromNanoseconds(double nanoseconds)
        => double.IsNaN(nanoseconds) || Math.Abs(nanoseconds) >= 9.2e18
            ? throw ScriptException.ArithmeticError("The duration is out of range")
            : new DurationValue((long)Math.Round(nanoseconds, MidpointRounding.AwayFromZero));

    /// <summary>
    /// Creates a duration from a <see cref="TimeSpan"/>.
    /// </summary>
    /// <param name="span">The time span.</param>
    /// <returns>The duration.</returns>
    public static DurationValue FromTimeSpan(TimeSpan span)
        => new(span.Ticks * 100);

    /// <summary>
    /// Parses text such as <c>250Milliseconds</c> or <c>1.5Seconds</c>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="duration">The parsed duration.</param>
    /// <returns>Whether the text is a duration.</returns>
    public static bool TryParse(string text, [NotNullWhen(true)] out DurationValue? duration)
    {
        duration = null;
        string trimmed = text.Trim();
        int split = 0;
        while (split < trimmed.Length && (char.IsDigit(trimmed[split]) || trimmed[split] is '.' or '-' or '+'))
        {
            split++;
        }

        if (split == 0 || split == trimmed.Length || !double.TryParse(trimmed.AsSpan(0, split), NumberStyles.Float, CultureInfo.InvariantCulture, out double amount))
        {
            return false;
        }

        try
        {
            duration = FromUnit(amount, trimmed[split..].Trim());
        }
        catch (ScriptException)
        {
            return false;
        }

        return duration is not null;
    }

    /// <summary>
    /// Gets the length in nanoseconds.
    /// </summary>
    public long Nanoseconds { get; } = nanoseconds;

    /// <inheritdoc />
    public override string TypeName => "Duration";

    /// <summary>
    /// Converts to a <see cref="TimeSpan"/>, truncating below 100 nanoseconds.
    /// </summary>
    /// <returns>The time span.</returns>
    public TimeSpan ToTimeSpan()
        => TimeSpan.FromTicks(Nanoseconds / 100);

    /// <summary>
    /// Expresses the duration in a unit as a float.
    /// </summary>
    /// <param name="unit">The singular lowercase unit name.</param>
    /// <returns>The amount.</returns>
    public double In(string unit)
        => (double)Nanoseconds / UnitNanoseconds[unit];

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is DurationValue duration && duration.Nanoseconds == Nanoseconds;

    /// <inheritdoc />
    public override int ValueHash()
        => Nanoseconds.GetHashCode();

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
    {
        long value = Nanoseconds;
        string unit = "Second";
        double divisor = 1_000_000_000;
        foreach (string candidate in new[] { "day", "hour", "minute", "second", "millisecond" })
        {
            if (value != 0 && value % UnitNanoseconds[candidate] == 0)
            {
                unit = char.ToUpperInvariant(candidate[0]) + candidate[1..];
                divisor = UnitNanoseconds[candidate];
                break;
            }
        }

        double amount = value / divisor;
        builder.Append(amount.ToString("0.#########", CultureInfo.InvariantCulture)).Append(unit);
        if (amount != 1)
        {
            builder.Append('s');
        }
    }
}
