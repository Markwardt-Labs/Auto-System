namespace Markwardt.ControlScript;

/// <summary>
/// A range <c>A..B</c> or <c>A..=B</c> of integers with an optional step; either end may be open (used by slices and patterns).
/// </summary>
/// <param name="start">The first value, or <see langword="null" /> when open.</param>
/// <param name="end">The end, or <see langword="null" /> when open.</param>
/// <param name="isInclusive">Whether the end is part of the range.</param>
/// <param name="step">The non-zero step.</param>
internal sealed class RangeValue(long? start, long? end, bool isInclusive, long step = 1) : ScriptValue
{
    /// <summary>
    /// Counts the values of a closed range without making it.
    /// </summary>
    /// <param name="start">The first value.</param>
    /// <param name="end">The end.</param>
    /// <param name="isInclusive">Whether the end is part of the range.</param>
    /// <param name="step">The step, a range with a step of zero having no values.</param>
    /// <returns>The number of values.</returns>
    public static long Count(long start, long end, bool isInclusive, long step = 1)
    {
        if (step == 0)
        {
            return 0;
        }

        long span = step > 0 ? end - start : start - end;
        long magnitude = Math.Abs(step);
        if (span < 0 || (span == 0 && !isInclusive))
        {
            return 0;
        }

        return isInclusive ? (span / magnitude) + 1 : ((span - 1) / magnitude) + 1;
    }

    /// <summary>
    /// Gets the first value, or <see langword="null" /> when open.
    /// </summary>
    public long? Start { get; } = start;

    /// <summary>
    /// Gets the end, or <see langword="null" /> when open.
    /// </summary>
    public long? End { get; } = end;

    /// <summary>
    /// Gets whether the end is part of the range.
    /// </summary>
    public bool IsInclusive { get; } = isInclusive;

    /// <summary>
    /// Gets the step between values.
    /// </summary>
    public long Step { get; } = step;

    /// <summary>
    /// Gets whether both ends are given.
    /// </summary>
    public bool IsClosed => Start is not null && End is not null;

    /// <summary>
    /// Gets the number of values of a closed range.
    /// </summary>
    public long Length => IsClosed ? Count(Start!.Value, End!.Value, IsInclusive, Step) : throw ScriptException.ValueError("An open range has no length");

    /// <inheritdoc />
    public override string TypeName => "Range";

    /// <summary>
    /// Enumerates the values of a closed range.
    /// </summary>
    /// <returns>The values in order.</returns>
    /// <exception cref="ScriptException">The range is open or its step is zero.</exception>
    public IEnumerable<long> Values()
    {
        if (!IsClosed || Step == 0)
        {
            throw ScriptException.ValueError("Only a closed range with a non-zero step can be iterated");
        }

        long count = Length;
        for (long index = 0; index < count; index++)
        {
            yield return checked(Start!.Value + (index * Step));
        }
    }

    /// <summary>
    /// Resolves the range against a sequence length for slicing, clamping out-of-range ends.
    /// </summary>
    /// <param name="length">The length of the sequence.</param>
    /// <returns>The first index and the number of items.</returns>
    public (int Start, int Count) Resolve(int length)
    {
        long first = Start is null ? 0 : (Start.Value < 0 ? Start.Value + length : Start.Value);
        long last = End is null ? length : (End.Value < 0 ? End.Value + length : End.Value + (IsInclusive ? 1 : 0));
        first = Math.Clamp(first, 0, length);
        last = Math.Clamp(last, 0, length);
        return ((int)first, (int)Math.Max(0, last - first));
    }

    /// <summary>
    /// Tests whether a number lies in the range (for <c>in</c> and patterns).
    /// </summary>
    /// <param name="number">The number.</param>
    /// <returns>Whether it is in the range.</returns>
    public bool Contains(double number)
    {
        bool withinBounds;
        if (Step > 0)
        {
            withinBounds = (Start is null || number >= Start.Value) && (End is null || (IsInclusive ? number <= End.Value : number < End.Value));
        }
        else
        {
            withinBounds = (Start is null || number <= Start.Value) && (End is null || (IsInclusive ? number >= End.Value : number > End.Value));
        }

        return withinBounds && (Start is null || Math.Abs(Step) == 1 || (number - Start.Value) % Step == 0);
    }

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is RangeValue range && range.Start == Start && range.End == End && range.IsInclusive == IsInclusive && range.Step == Step;

    /// <inheritdoc />
    public override int ValueHash()
        => HashCode.Combine(Start, End, IsInclusive, Step);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
    {
        if (Step != 1)
        {
            builder.Append("Range(").Append(Start?.ToString(CultureInfo.InvariantCulture) ?? "null").Append(", ")
                .Append(End?.ToString(CultureInfo.InvariantCulture) ?? "null").Append(", ").Append(Step.ToString(CultureInfo.InvariantCulture)).Append(')');
            return;
        }

        builder.Append(Start?.ToString(CultureInfo.InvariantCulture)).Append(IsInclusive ? "..=" : "..").Append(End?.ToString(CultureInfo.InvariantCulture));
    }
}
