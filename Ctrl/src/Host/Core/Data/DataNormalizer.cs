namespace Markwardt.ControlScript;

/// <summary>
/// Reduces script values to the plain data every text format can write (null, booleans, numbers, strings, lists and maps), following the serialization rules: records become maps keyed by field names, enumeration members their name, colors <c>#rrggbbaa</c> strings and durations milliseconds.
/// </summary>
internal interface IDataNormalizer
{
    /// <summary>
    /// Normalizes a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="keyStyle">A member of <c>KeyStyle</c> applied to field names and map keys, or <see langword="null" /> for as written.</param>
    /// <param name="format">The format name used in error messages.</param>
    /// <returns>The plain value.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for a value that cannot be written (functions, handles, cycles) and a <c>ValueError</c> for a number the format cannot hold.</exception>
    ScriptValue Normalize(ScriptValue value, EnumerationMember? keyStyle, string format);
}

/// <summary>
/// The default normalizer.
/// </summary>
internal sealed class DataNormalizer : IDataNormalizer
{
    /// <inheritdoc />
    public ScriptValue Normalize(ScriptValue value, EnumerationMember? keyStyle, string format)
        => Walk(value, keyStyle, format, new HashSet<ScriptValue>(ReferenceEqualityComparer.Instance));

    private ScriptValue Walk(ScriptValue value, EnumerationMember? keyStyle, string format, HashSet<ScriptValue> path)
    {
        ScriptException.EnsureStack();
        switch (value)
        {
            case NullValue or BooleanValue or IntegerValue or StringValue:
                return value;
            case FloatValue number:
                return double.IsFinite(number.Value) ? value : throw ScriptException.ValueError($"{format} cannot hold the number {number.Describe()}");
            case EnumerationMember member:
                return new StringValue(member.Name);
            case ColorValue color:
                return new StringValue(color.ToHexadecimalWithAlpha());
            case DurationValue duration:
                return duration.Nanoseconds % 1_000_000 == 0 ? new IntegerValue(duration.Nanoseconds / 1_000_000) : new FloatValue(duration.Nanoseconds / 1_000_000.0);
            case ListValue or MapValue or RecordValue:
                if (!path.Add(value))
                {
                    throw ScriptException.TypeError($"Cannot serialize a cyclic value to {format}");
                }

                ScriptValue result = value switch
                {
                    ListValue list => ListValue.Of(list.Items.Select(item => Walk(item, keyStyle, format, path))),
                    MapValue map => MapValue.Of(map.Entries.Select(entry => new KeyValuePair<string, ScriptValue>(Style(entry.Key, keyStyle), Walk(entry.Value, keyStyle, format, path)))),
                    _ => WalkRecord((RecordValue)value, keyStyle, format, path),
                };

                path.Remove(value);
                return result;
            default:
                throw ScriptException.TypeError($"Cannot serialize a {value.TypeName} to {format}");
        }
    }

    private MapValue WalkRecord(RecordValue record, EnumerationMember? keyStyle, string format, HashSet<ScriptValue> path)
    {
        MapValue map = new();
        for (int index = 0; index < record.Type.Fields.Count; index++)
        {
            map.Entries[Style(record.Type.Fields[index].Name, keyStyle)] = Walk(record.GetAt(index), keyStyle, format, path);
        }

        return map;
    }

    private string Style(string key, EnumerationMember? keyStyle)
        => keyStyle is null ? key : keyStyle.RewriteKey(key);
}
