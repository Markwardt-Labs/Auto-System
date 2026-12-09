namespace Markwardt.ControlScript;

/// <summary>
/// A mutable collection of distinct values (by <c>==</c>) that iterates in insertion order.
/// </summary>
internal sealed class SetValue : MutableValue
{
    /// <summary>
    /// Creates a set of the distinct items.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The new set.</returns>
    public static SetValue Of(IEnumerable<ScriptValue> items)
    {
        SetValue set = new();
        foreach (ScriptValue item in items)
        {
            set.Entries.TryAdd(item, true);
        }

        return set;
    }

    /// <summary>
    /// Gets the backing items; mutate through the set methods so <see cref="MutableValue.Changed"/> is raised.
    /// </summary>
    public OrderedDictionary<ScriptValue, bool> Entries { get; } = [];

    /// <summary>
    /// Gets the number of items.
    /// </summary>
    public int Count => Entries.Count;

    /// <inheritdoc />
    public override string TypeName => "Set";

    /// <summary>
    /// Gets the items in insertion order.
    /// </summary>
    public IEnumerable<ScriptValue> Items => Entries.Keys;

    /// <summary>
    /// Tests membership.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>Whether the set contains an equal item.</returns>
    public bool Contains(ScriptValue item)
        => Entries.ContainsKey(item);

    /// <summary>
    /// Adds an item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>Whether the set changed.</returns>
    public bool Add(ScriptValue item)
    {
        if (!Entries.TryAdd(item, true))
        {
            return false;
        }

        NotifyChanged();
        return true;
    }

    /// <summary>
    /// Removes an item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>Whether the set changed.</returns>
    public bool Remove(ScriptValue item)
    {
        if (!Entries.Remove(item))
        {
            return false;
        }

        NotifyChanged();
        return true;
    }

    /// <summary>
    /// Removes every item.
    /// </summary>
    public void Clear()
    {
        Entries.Clear();
        NotifyChanged();
    }

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is SetValue set && (ReferenceEquals(set, this) || (set.Count == Count && Entries.Keys.All(set.Contains)));

    /// <inheritdoc />
    public override int ValueHash()
    {
        int hash = Count;
        foreach (ScriptValue item in Entries.Keys)
        {
            hash ^= item.ValueHash();
        }

        return hash;
    }

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
    {
        if (!visiting.Add(this))
        {
            builder.Append("<cycle>");
            return;
        }

        builder.Append("Set([");
        bool first = true;
        foreach (ScriptValue item in Entries.Keys)
        {
            if (!first)
            {
                builder.Append(", ");
            }

            first = false;
            item.DescribeInto(builder, visiting);
        }

        builder.Append("])");
        visiting.Remove(this);
    }
}
