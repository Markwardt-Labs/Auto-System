namespace Markwardt.ControlScript;

/// <summary>
/// The items of a list. They are kept as <see cref="Slot"/>s, so a list of integers, numbers or conditions holds the values themselves instead of an object for each. Reading through the
/// <see cref="ScriptValue"/> interface boxes such an item as it is read; the bytecode machine reads and writes slots directly and never boxes.
/// </summary>
internal sealed class ValueList : IList<ScriptValue>, IReadOnlyList<ScriptValue>
{
    /// <summary>
    /// Creates an empty list.
    /// </summary>
    public ValueList()
    {
    }

    /// <summary>
    /// Creates a list with items.
    /// </summary>
    /// <param name="items">The items.</param>
    public ValueList(IEnumerable<ScriptValue> items)
        => AddRange(items);

    private Slot[] slots = [];

    /// <inheritdoc />
    public int Count { get; private set; }

    /// <inheritdoc />
    public bool IsReadOnly => false;

    /// <inheritdoc />
    public ScriptValue this[int index]
    {
        get => GetSlot(index).Value!;
        set => SetSlot(index, Slot.From(value));
    }

    /// <summary>
    /// Gets an item without boxing it.
    /// </summary>
    /// <param name="index">The position.</param>
    /// <returns>The item.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The position is not in the list.</exception>
    public Slot GetSlot(int index)
        => (uint)index < (uint)Count ? slots[index] : throw new ArgumentOutOfRangeException(nameof(index));

    /// <summary>
    /// Replaces an item.
    /// </summary>
    /// <param name="index">The position.</param>
    /// <param name="value">The item.</param>
    /// <exception cref="ArgumentOutOfRangeException">The position is not in the list.</exception>
    public void SetSlot(int index, Slot value)
    {
        if ((uint)index >= (uint)Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        slots[index] = value;
    }

    /// <summary>
    /// Appends an item without boxing it.
    /// </summary>
    /// <param name="value">The item.</param>
    public void AddSlot(Slot value)
    {
        if (Count == slots.Length)
        {
            Array.Resize(ref slots, Count == 0 ? 4 : Count * 2);
        }

        slots[Count++] = value;
    }

    /// <inheritdoc />
    public void Add(ScriptValue item)
        => AddSlot(Slot.From(item));

    /// <summary>
    /// Appends items.
    /// </summary>
    /// <param name="items">The items.</param>
    public void AddRange(IEnumerable<ScriptValue> items)
    {
        if (items is ValueList other)
        {
            for (int index = 0; index < other.Count; index++)
            {
                AddSlot(other.slots[index]);
            }

            return;
        }

        foreach (ScriptValue item in items)
        {
            Add(item);
        }
    }

    /// <inheritdoc />
    public void Insert(int index, ScriptValue item)
    {
        if ((uint)index > (uint)Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        AddSlot(default);
        Array.Copy(slots, index, slots, index + 1, Count - index - 1);
        slots[index] = Slot.From(item);
    }

    /// <inheritdoc />
    public void RemoveAt(int index)
    {
        if ((uint)index >= (uint)Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        Count--;
        Array.Copy(slots, index + 1, slots, index, Count - index);
        slots[Count] = default;
    }

    /// <inheritdoc />
    public bool Remove(ScriptValue item)
    {
        int index = IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    /// <inheritdoc />
    public void Clear()
    {
        Array.Clear(slots, 0, Count);
        Count = 0;
    }

    /// <inheritdoc />
    public int IndexOf(ScriptValue item)
        => IndexOf(Slot.From(item));

    /// <summary>
    /// Finds the first item equal to a value without boxing it.
    /// </summary>
    /// <param name="wanted">The value.</param>
    /// <returns>The position, or -1.</returns>
    public int IndexOf(Slot wanted)
    {
        for (int index = 0; index < Count; index++)
        {
            if (slots[index].ValueEquals(wanted))
            {
                return index;
            }
        }

        return -1;
    }

    /// <inheritdoc />
    public bool Contains(ScriptValue item)
        => IndexOf(item) >= 0;

    /// <summary>
    /// Finds the first item that satisfies a test.
    /// </summary>
    /// <param name="match">The test.</param>
    /// <returns>The position, or -1.</returns>
    public int FindIndex(Predicate<ScriptValue> match)
    {
        for (int index = 0; index < Count; index++)
        {
            if (match(slots[index].Value!))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Copies the items as they are now, for a loop that has to be safe against changes to the list.
    /// </summary>
    /// <returns>The items.</returns>
    public Slot[] ToSlots()
        => slots[..Count];

    /// <summary>
    /// Reverses the order of the items.
    /// </summary>
    public void Reverse()
        => Array.Reverse(slots, 0, Count);

    /// <inheritdoc />
    public void CopyTo(ScriptValue[] array, int arrayIndex)
    {
        for (int index = 0; index < Count; index++)
        {
            array[arrayIndex + index] = slots[index].Value!;
        }
    }

    /// <summary>
    /// Enumerates the items as the list is at the time of each step, so an item added or removed during a loop is seen by it.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<ScriptValue> GetEnumerator()
    {
        for (int index = 0; index < Count; index++)
        {
            yield return slots[index].Value!;
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();
}
