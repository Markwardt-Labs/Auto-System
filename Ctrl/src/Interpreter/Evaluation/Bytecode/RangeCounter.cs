namespace Markwardt.ControlScript;

/// <summary>
/// Counts through a closed range for a <c>for</c> loop without making an object for each integer.
/// </summary>
/// <param name="range">The range, which is closed and has a step other than zero.</param>
internal sealed class RangeCounter(RangeValue range) : SlotCursor
{
    private readonly long count = range.Length;
    private long index = -1;

    /// <inheritdoc />
    public override bool MoveNext()
    {
        if (++index >= count)
        {
            return false;
        }

        Current = Slot.FromInteger(checked(range.Start!.Value + (index * range.Step)));
        return true;
    }
}
