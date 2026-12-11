namespace Markwardt.ControlScript;

/// <summary>
/// Reads the items of a list for a <c>for</c> loop. It looks at the list at each step, so an item added or removed by the loop is seen by it.
/// </summary>
/// <param name="list">The list.</param>
internal sealed class ListCursor(ListValue list) : SlotCursor
{
    private int index = -1;

    /// <inheritdoc />
    public override bool MoveNext()
    {
        if (++index >= list.Count)
        {
            return false;
        }

        Current = list.GetSlot(index);
        return true;
    }
}
