namespace Markwardt.ControlScript;

/// <summary>
/// The entries of a map, in insertion order. They are kept as <see cref="Slot"/>s, so a map of integers, numbers or conditions holds the values themselves instead of an object for each. Reading through the
/// <see cref="ScriptValue"/> interface boxes such a value as it is read; the bytecode machine reads and writes slots directly and never boxes.
/// </summary>
internal sealed class ValueMap : IDictionary<string, ScriptValue>, IReadOnlyDictionary<string, ScriptValue>
{
    private readonly OrderedDictionary<string, Slot> entries = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public int Count => entries.Count;

    /// <inheritdoc />
    public bool IsReadOnly => false;

    /// <inheritdoc />
    public ICollection<string> Keys => entries.Keys;

    /// <summary>
    /// Gets the values in order, as a copy.
    /// </summary>
    public ICollection<ScriptValue> Values => [.. entries.Values.Select(slot => slot.Value!)];

    IEnumerable<string> IReadOnlyDictionary<string, ScriptValue>.Keys => entries.Keys;

    IEnumerable<ScriptValue> IReadOnlyDictionary<string, ScriptValue>.Values => Values;

    /// <inheritdoc />
    public ScriptValue this[string key]
    {
        get => entries[key].Value!;
        set => entries[key] = Slot.From(value);
    }

    /// <summary>
    /// Reads a value without boxing it.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value, when this returns <see langword="true" />.</param>
    /// <returns>Whether the key exists.</returns>
    public bool TryGetSlot(string key, out Slot value)
        => entries.TryGetValue(key, out value);

    /// <summary>
    /// Sets a value without boxing it, keeping the position of an existing key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void SetSlot(string key, Slot value)
        => entries[key] = value;

    /// <inheritdoc />
    public void Add(string key, ScriptValue value)
        => entries.Add(key, Slot.From(value));

    /// <inheritdoc />
    public void Add(KeyValuePair<string, ScriptValue> item)
        => Add(item.Key, item.Value);

    /// <summary>
    /// Adds a value when the key does not exist yet.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns>Whether it was added.</returns>
    public bool TryAdd(string key, ScriptValue value)
        => entries.TryAdd(key, Slot.From(value));

    /// <inheritdoc />
    public void Clear()
        => entries.Clear();

    /// <inheritdoc />
    public bool Contains(KeyValuePair<string, ScriptValue> item)
        => entries.TryGetValue(item.Key, out Slot slot) && slot.ValueEquals(Slot.From(item.Value));

    /// <inheritdoc />
    public bool ContainsKey(string key)
        => entries.ContainsKey(key);

    /// <inheritdoc />
    public void CopyTo(KeyValuePair<string, ScriptValue>[] array, int arrayIndex)
    {
        foreach (KeyValuePair<string, Slot> entry in entries)
        {
            array[arrayIndex++] = new(entry.Key, entry.Value.Value!);
        }
    }

    /// <inheritdoc />
    public bool Remove(string key)
        => entries.Remove(key);

    /// <summary>
    /// Removes a key and gives its value.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The old value, when this returns <see langword="true" />.</param>
    /// <returns>Whether the key existed.</returns>
    public bool Remove(string key, [MaybeNullWhen(false)] out ScriptValue value)
    {
        if (entries.Remove(key, out Slot slot))
        {
            value = slot.Value!;
            return true;
        }

        value = null;
        return false;
    }

    /// <inheritdoc />
    public bool Remove(KeyValuePair<string, ScriptValue> item)
        => Contains(item) && entries.Remove(item.Key);

    /// <inheritdoc />
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out ScriptValue value)
    {
        if (entries.TryGetValue(key, out Slot slot))
        {
            value = slot.Value!;
            return true;
        }

        value = null;
        return false;
    }

    /// <summary>
    /// Copies the entries as they are now, for a loop that has to be safe against changes to the map.
    /// </summary>
    /// <returns>The entries in order, with their values unboxed.</returns>
    public KeyValuePair<string, Slot>[] ToSlotEntries()
        => [.. entries];

    /// <summary>
    /// Enumerates the entries, which throws when the map changes during the loop.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<KeyValuePair<string, ScriptValue>> GetEnumerator()
    {
        foreach (KeyValuePair<string, Slot> entry in entries)
        {
            yield return new(entry.Key, entry.Value.Value!);
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();
}
