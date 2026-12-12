namespace Markwardt.ControlScript;

/// <summary>
/// An instance of a record type: mutable, with reference semantics and structural equality.
/// </summary>
internal sealed class RecordValue : MutableValue
{
    /// <summary>
    /// Creates an instance from already checked field values.
    /// </summary>
    /// <param name="type">The record type.</param>
    /// <param name="values">One value per field in declaration order.</param>
    public RecordValue(RecordType type, ScriptValue[] values)
    {
        Type = type;
        slots = new Slot[values.Length];
        for (int index = 0; index < values.Length; index++)
        {
            slots[index] = Slot.From(values[index]);
        }
    }

    /// <summary>
    /// Creates an instance from already checked field slots.
    /// </summary>
    /// <param name="type">The record type.</param>
    /// <param name="slots">One slot per field in declaration order, owned by the instance.</param>
    public RecordValue(RecordType type, Slot[] slots)
    {
        Type = type;
        this.slots = slots;
    }

    private readonly Slot[] slots;

    /// <summary>
    /// Gets the record type.
    /// </summary>
    public RecordType Type { get; }

    /// <inheritdoc />
    public override string TypeName => Type.Name;

    /// <summary>
    /// Reads a field.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ScriptException">The field does not exist.</exception>
    public ScriptValue Get(string name)
        => slots[Type.RequireIndex(name)].Value!;

    /// <summary>
    /// Reads a field by position.
    /// </summary>
    /// <param name="index">The field index.</param>
    /// <returns>The value.</returns>
    public ScriptValue GetAt(int index)
        => slots[index].Value!;

    /// <summary>
    /// Reads a field by position without boxing it.
    /// </summary>
    /// <param name="index">The field index.</param>
    /// <returns>The value.</returns>
    public Slot GetSlotAt(int index)
        => slots[index];

    /// <summary>
    /// Assigns a field by position, checking it against the field's type without boxing an integer, a number or a condition that passes.
    /// </summary>
    /// <param name="index">The field index.</param>
    /// <param name="value">The new value.</param>
    /// <exception cref="ScriptException">The value does not fit the field's type.</exception>
    public void SetSlotAt(int index, Slot value)
    {
        RecordField field = Type.Fields[index];
        try
        {
            slots[index] = field.Type.Coerce(value);
        }
        catch (ScriptException exception)
        {
            throw ScriptException.TypeError($"Field {field.Name} of {Type.Name}: {exception.Message}");
        }

        NotifyChanged();
    }

    /// <summary>
    /// Assigns a field, checking it against the field's type.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <param name="value">The new value.</param>
    /// <exception cref="ScriptException">The field does not exist or the value does not fit its type.</exception>
    public void Set(string name, ScriptValue value)
        => SetSlotAt(Type.RequireIndex(name), Slot.From(value));

    /// <summary>
    /// Makes a copy with some fields changed.
    /// </summary>
    /// <param name="changes">The new values by field name.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ScriptException">A field does not exist or a value does not fit.</exception>
    public RecordValue With(IEnumerable<KeyValuePair<string, ScriptValue>> changes)
    {
        RecordValue copy = Clone();
        foreach (KeyValuePair<string, ScriptValue> change in changes)
        {
            copy.Set(change.Key, change.Value);
        }

        return copy;
    }

    /// <summary>
    /// Makes a shallow copy.
    /// </summary>
    /// <returns>The copy.</returns>
    public RecordValue Clone()
        => new(Type, [.. slots]);

    /// <summary>
    /// Converts to a map keyed by field names rewritten in a key style.
    /// </summary>
    /// <param name="keyStyle">A member of <c>KeyStyle</c>, or <see langword="null" /> for <c>AsWritten</c>.</param>
    /// <returns>The map.</returns>
    public MapValue ToMap(EnumerationMember? keyStyle = null)
    {
        MapValue map = new();
        for (int index = 0; index < slots.Length; index++)
        {
            string key = keyStyle is null ? Type.Fields[index].Name : keyStyle.RewriteKey(Type.Fields[index].Name);
            map.Entries.SetSlot(key, slots[index]);
        }

        return map;
    }

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is not RecordValue record || !ReferenceEquals(record.Type, Type))
        {
            return false;
        }

        ScriptException.EnsureStack();
        for (int index = 0; index < slots.Length; index++)
        {
            if (!slots[index].ValueEquals(record.slots[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override int ValueHash()
    {
        HashCode hash = new();
        hash.Add(Type.Name);
        foreach (Slot slot in slots)
        {
            hash.Add(slot.Value!.ValueHash());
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

        builder.Append(Type.Name).Append('(');
        for (int index = 0; index < slots.Length; index++)
        {
            if (index > 0)
            {
                builder.Append(", ");
            }

            builder.Append(Type.Fields[index].Name).Append(": ");
            slots[index].Value!.DescribeInto(builder, visiting);
        }

        builder.Append(')');
        visiting.Remove(this);
    }

    /// <inheritdoc />
    internal override void DumpInto(StringBuilder builder, int indent, HashSet<ScriptValue> visiting)
        => DumpEntries(builder, indent, visiting, Type.Name + "(", ")", [.. slots.Select((slot, index) => new KeyValuePair<string?, ScriptValue>(Type.Fields[index].Name, slot.Value!))]);
}
