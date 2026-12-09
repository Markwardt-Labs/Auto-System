namespace Markwardt.ControlScript;

/// <summary>
/// Copies mutable values, shallowly or deeply.
/// </summary>
internal static class Cloner
{
    /// <summary>
    /// Copies a list, map, set or record; other values are immutable and returned as they are.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="isDeep">Whether nested lists, maps, sets and records are copied too.</param>
    /// <returns>The copy.</returns>
    public static ScriptValue Clone(ScriptValue value, bool isDeep)
    {
        ScriptException.EnsureStack();
        ScriptValue Next(ScriptValue item)
            => isDeep ? Clone(item, true) : item;

        return value switch
        {
            ListValue list => ListValue.Of(list.Items.Select(Next)),
            MapValue map => MapValue.Of(map.Entries.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, Next(entry.Value)))),
            SetValue set => SetValue.Of(set.Items.Select(Next)),
            RecordValue record => new RecordValue(record.Type, [.. Enumerable.Range(0, record.Type.Fields.Count).Select(index => Next(record.GetAt(index)))]),
            _ => value,
        };
    }
}
