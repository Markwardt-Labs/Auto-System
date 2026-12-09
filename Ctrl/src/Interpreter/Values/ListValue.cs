namespace Markwardt.ControlScript;

/// <summary>
/// An ordered, mutable list with reference semantics and structural equality.
/// </summary>
/// <param name="items">The backing items, owned by the list.</param>
internal sealed class ListValue(List<ScriptValue> items) : MutableValue
{
    /// <summary>
    /// Creates a list holding the given items.
    /// </summary>
    /// <param name="items">The items to copy.</param>
    /// <returns>The new list.</returns>
    public static ListValue Of(IEnumerable<ScriptValue> items)
        => new([.. items]);

    /// <summary>
    /// Creates an empty list.
    /// </summary>
    public ListValue()
        : this([])
    {
    }

    /// <summary>
    /// Gets the backing items; mutate through the list methods so <see cref="MutableValue.Changed"/> is raised.
    /// </summary>
    public List<ScriptValue> Items { get; } = items;

    /// <summary>
    /// Gets the number of items.
    /// </summary>
    public int Count => Items.Count;

    /// <inheritdoc />
    public override string TypeName => "List";

    /// <summary>
    /// Gets or sets an item.
    /// </summary>
    /// <param name="index">A zero-based index.</param>
    public ScriptValue this[int index]
    {
        get => Items[index];
        set
        {
            Items[index] = value;
            NotifyChanged();
        }
    }

    /// <summary>
    /// Appends an item.
    /// </summary>
    /// <param name="item">The item.</param>
    public void Add(ScriptValue item)
    {
        Items.Add(item);
        NotifyChanged();
    }

    /// <summary>
    /// Appends items.
    /// </summary>
    /// <param name="range">The items.</param>
    public void AddRange(IEnumerable<ScriptValue> range)
    {
        Items.AddRange(range.ToList());
        NotifyChanged();
    }

    /// <summary>
    /// Inserts an item.
    /// </summary>
    /// <param name="index">The position.</param>
    /// <param name="item">The item.</param>
    public void Insert(int index, ScriptValue item)
    {
        Items.Insert(index, item);
        NotifyChanged();
    }

    /// <summary>
    /// Removes and returns an item.
    /// </summary>
    /// <param name="index">The position.</param>
    /// <returns>The removed item.</returns>
    public ScriptValue RemoveAt(int index)
    {
        ScriptValue item = Items[index];
        Items.RemoveAt(index);
        NotifyChanged();
        return item;
    }

    /// <summary>
    /// Removes every item.
    /// </summary>
    public void Clear()
    {
        Items.Clear();
        NotifyChanged();
    }

    /// <summary>
    /// Replaces the content with other items.
    /// </summary>
    /// <param name="replacement">The new items.</param>
    public void Replace(IEnumerable<ScriptValue> replacement)
    {
        List<ScriptValue> copy = [.. replacement];
        Items.Clear();
        Items.AddRange(copy);
        NotifyChanged();
    }

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is not ListValue list || list.Count != Count)
        {
            return false;
        }

        ScriptException.EnsureStack();
        for (int index = 0; index < Count; index++)
        {
            if (!Items[index].ValueEquals(list.Items[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override int ValueHash()
    {
        ScriptException.EnsureStack();
        HashCode hash = new();
        hash.Add(Count);
        foreach (ScriptValue item in Items.Take(16))
        {
            hash.Add(item.ValueHash());
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
    {
        if (!visiting.Add(this))
        {
            builder.Append("<cycle>");
            return;
        }

        builder.Append('[');
        for (int index = 0; index < Items.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(", ");
            }

            Items[index].DescribeInto(builder, visiting);
        }

        builder.Append(']');
        visiting.Remove(this);
    }

    /// <inheritdoc />
    internal override void DumpInto(StringBuilder builder, int indent, HashSet<ScriptValue> visiting)
        => DumpEntries(builder, indent, visiting, "[", "]", [.. Items.Select(item => new KeyValuePair<string?, ScriptValue>(null, item))]);
}
