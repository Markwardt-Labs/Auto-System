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
    /// <param name="values">One value per field in declaration order, owned by the instance.</param>
    public RecordValue(RecordType type, ScriptValue[] values)
    {
        Type = type;
        this.values = values;
    }

    private readonly ScriptValue[] values;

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
        => values[Type.RequireIndex(name)];

    /// <summary>
    /// Reads a field by position.
    /// </summary>
    /// <param name="index">The field index.</param>
    /// <returns>The value.</returns>
    public ScriptValue GetAt(int index)
        => values[index];

    /// <summary>
    /// Assigns a field, checking it against the field's type.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <param name="value">The new value.</param>
    /// <exception cref="ScriptException">The field does not exist or the value does not fit its type.</exception>
    public void Set(string name, ScriptValue value)
    {
        int index = Type.RequireIndex(name);
        RecordField field = Type.Fields[index];
        try
        {
            values[index] = field.Type.Coerce(value);
        }
        catch (ScriptException exception)
        {
            throw ScriptException.TypeError($"Field {field.Name} of {Type.Name}: {exception.Message}");
        }

        NotifyChanged();
    }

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
        => new(Type, [.. values]);

    /// <summary>
    /// Converts to a map keyed by field names rewritten in a key style.
    /// </summary>
    /// <param name="keyStyle">A member of <c>KeyStyle</c>, or <see langword="null" /> for <c>AsWritten</c>.</param>
    /// <returns>The map.</returns>
    public MapValue ToMap(EnumerationMember? keyStyle = null)
    {
        MapValue map = new();
        for (int index = 0; index < values.Length; index++)
        {
            string key = keyStyle is null ? Type.Fields[index].Name : keyStyle.RewriteKey(Type.Fields[index].Name);
            map.Entries[key] = values[index];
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
        return values.Zip(record.values).All(pair => pair.First.ValueEquals(pair.Second));
    }

    /// <inheritdoc />
    public override int ValueHash()
    {
        HashCode hash = new();
        hash.Add(Type.Name);
        foreach (ScriptValue value in values)
        {
            hash.Add(value.ValueHash());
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
        for (int index = 0; index < values.Length; index++)
        {
            if (index > 0)
            {
                builder.Append(", ");
            }

            builder.Append(Type.Fields[index].Name).Append(": ");
            values[index].DescribeInto(builder, visiting);
        }

        builder.Append(')');
        visiting.Remove(this);
    }

    /// <inheritdoc />
    internal override void DumpInto(StringBuilder builder, int indent, HashSet<ScriptValue> visiting)
        => DumpEntries(builder, indent, visiting, Type.Name + "(", ")", [.. values.Select((value, index) => new KeyValuePair<string?, ScriptValue>(Type.Fields[index].Name, value))]);
}
