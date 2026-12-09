namespace Markwardt.ControlScript;

/// <summary>
/// Copies values that cross an instance boundary (<c>Send</c>, <c>Call</c> arguments and results, <c>Result</c>): only JSON-compatible values may cross, and they are copied so two instances never share a mutable value.
/// </summary>
internal interface IValueCopier
{
    /// <summary>
    /// Copies a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The copy: null, booleans, numbers and strings as they are, lists and maps copied deeply, records as maps of their fields, enumeration members as their names and durations as milliseconds.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for a function, a handle or a cyclic value.</exception>
    ScriptValue Copy(ScriptValue value);
}

/// <inheritdoc />
internal sealed class ValueCopier : IValueCopier
{
    /// <inheritdoc />
    public ScriptValue Copy(ScriptValue value)
        => Copy(value, new HashSet<ScriptValue>(ReferenceEqualityComparer.Instance));

    private ScriptValue Copy(ScriptValue value, HashSet<ScriptValue> visiting)
    {
        ScriptException.EnsureStack();
        switch (value)
        {
            case NullValue or BooleanValue or IntegerValue or FloatValue or StringValue:
                return value;
            case EnumerationMember member:
                return new StringValue(member.Name);
            case DurationValue duration:
                return new IntegerValue((long)duration.ToTimeSpan().TotalMilliseconds);
            case ColorValue:
                return new StringValue(value.ToText());
            case ListValue or MapValue or RecordValue or SetValue:
                if (!visiting.Add(value))
                {
                    throw ScriptException.TypeError("A cyclic value cannot cross an instance boundary");
                }

                try
                {
                    return value switch
                    {
                        ListValue list => ListValue.Of(list.Items.Select(item => Copy(item, visiting))),
                        SetValue set => ListValue.Of(set.Items.Select(item => Copy(item, visiting))),
                        MapValue map => MapValue.Of(map.Entries.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, Copy(entry.Value, visiting)))),
                        RecordValue record => MapValue.Of(Enumerable.Range(0, record.Type.Fields.Count).Select(index => new KeyValuePair<string, ScriptValue>(record.Type.Fields[index].Name, Copy(record.GetAt(index), visiting)))),
                        _ => value,
                    };
                }
                finally
                {
                    visiting.Remove(value);
                }

            default:
                throw ScriptException.TypeError($"A {value.TypeName} cannot cross an instance boundary; only JSON-compatible values can");
        }
    }
}
