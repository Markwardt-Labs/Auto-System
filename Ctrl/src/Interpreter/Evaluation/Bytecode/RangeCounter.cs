namespace Markwardt.ControlScript;

/// <summary>
/// Counts through a closed range for a <c>for</c> loop without making an object for each integer.
/// </summary>
/// <param name="range">The range, which is closed and has a step other than zero.</param>
internal sealed class RangeCounter(RangeValue range)
{
    private readonly long count = range.Length;
    private long index = -1;

    /// <summary>
    /// Gets the integer the counter is at.
    /// </summary>
    public long Current { get; private set; }

    /// <summary>
    /// Moves to the next integer of the range.
    /// </summary>
    /// <returns>Whether there was one.</returns>
    public bool MoveNext()
    {
        if (++index >= count)
        {
            return false;
        }

        Current = checked(range.Start!.Value + (index * range.Step));
        return true;
    }
}
