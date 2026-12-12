namespace Markwardt.ControlScript;

/// <summary>
/// An insertion-ordered, mutable map with string keys, reference semantics and structural equality.
/// </summary>
internal sealed class MapValue : MutableValue
{
    /// <summary>
    /// Creates a map from entries.
    /// </summary>
    /// <param name="entries">The entries, later keys replacing earlier ones.</param>
    /// <returns>The new map.</returns>
    public static MapValue Of(IEnumerable<KeyValuePair<string, ScriptValue>> entries)
    {
        MapValue map = new();
        foreach (KeyValuePair<string, ScriptValue> entry in entries)
        {
            map.Entries[entry.Key] = entry.Value;
        }

        return map;
    }

    /// <summary>
    /// Gets the backing entries; mutate through the map methods so <see cref="MutableValue.Changed"/> is raised.
    /// </summary>
    public ValueMap Entries { get; } = new();

    /// <summary>
    /// Gets the number of entries.
    /// </summary>
    public int Count => Entries.Count;

    /// <inheritdoc />
    public override string TypeName => "Map";

    /// <summary>
    /// Gets the value of a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or <see cref="NullValue.Instance"/> when the key is missing.</returns>
    public ScriptValue Get(string key)
        => Entries.TryGetValue(key, out ScriptValue? value) ? value : NullValue.Instance;

    /// <summary>
    /// Gets the value of a key without boxing it.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or the slot of <c>null</c> when the key is missing.</returns>
    public Slot GetSlot(string key)
        => Entries.TryGetSlot(key, out Slot value) ? value : Slot.Null;

    /// <summary>
    /// Sets the value of a key without boxing it, keeping its position when it exists.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void SetSlot(string key, Slot value)
    {
        Entries.SetSlot(key, value);
        NotifyChanged();
    }

    /// <summary>
    /// Sets the value of a key, keeping its position when it exists.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void Set(string key, ScriptValue value)
    {
        Entries[key] = value;
        NotifyChanged();
    }

    /// <summary>
    /// Removes a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The old value, or <see cref="NullValue.Instance"/>.</returns>
    public ScriptValue Remove(string key)
    {
        if (!Entries.Remove(key, out ScriptValue? old))
        {
            return NullValue.Instance;
        }

        NotifyChanged();
        return old;
    }

    /// <summary>
    /// Removes every entry.
    /// </summary>
    public void Clear()
    {
        Entries.Clear();
        NotifyChanged();
    }

    /// <summary>
    /// Copies every entry of another map into this one.
    /// </summary>
    /// <param name="other">The other map.</param>
    public void Update(MapValue other)
    {
        foreach (KeyValuePair<string, ScriptValue> entry in other.Entries.ToList())
        {
            Entries[entry.Key] = entry.Value;
        }

        NotifyChanged();
    }

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is not MapValue map || map.Count != Count)
        {
            return false;
        }

        ScriptException.EnsureStack();
        foreach (KeyValuePair<string, ScriptValue> entry in Entries)
        {
            if (!map.Entries.TryGetValue(entry.Key, out ScriptValue? value) || !entry.Value.ValueEquals(value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override int ValueHash()
    {
        int hash = Count;
        foreach (string key in Entries.Keys)
        {
            hash ^= string.GetHashCode(key, StringComparison.Ordinal);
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

        builder.Append("Map(");
        bool first = true;
        foreach (KeyValuePair<string, ScriptValue> entry in Entries)
        {
            if (!first)
            {
                builder.Append(", ");
            }

            first = false;
            builder.Append(Label(entry.Key)).Append(": ");
            entry.Value.DescribeInto(builder, visiting);
        }

        builder.Append(')');
        visiting.Remove(this);
    }

    /// <inheritdoc />
    internal override void DumpInto(StringBuilder builder, int indent, HashSet<ScriptValue> visiting)
        => DumpEntries(builder, indent, visiting, "Map(", ")", [.. Entries.Select(entry => new KeyValuePair<string?, ScriptValue>(Label(entry.Key), entry.Value))]);

    private string Label(string key)
        => key.Length > 0 && (char.IsLetter(key[0]) || key[0] == '_') && key.All(character => char.IsLetterOrDigit(character) || character == '_') ? key : TextValue.Quote(key);
}
