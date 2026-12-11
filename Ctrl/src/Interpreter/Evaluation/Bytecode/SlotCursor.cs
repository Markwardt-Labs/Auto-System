namespace Markwardt.ControlScript;

/// <summary>
/// Steps through the items of a <c>for</c> loop one slot at a time, so that counting through a range or reading a list makes no object for an integer, a number or a condition.
/// </summary>
internal abstract class SlotCursor
{
    /// <summary>
    /// Gets the item the cursor is at.
    /// </summary>
    public Slot Current { get; protected set; }

    /// <summary>
    /// Moves to the next item.
    /// </summary>
    /// <returns>Whether there was one.</returns>
    public abstract bool MoveNext();
}
