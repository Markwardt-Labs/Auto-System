namespace Markwardt.ControlScript;

/// <summary>
/// Reads and writes Toml text.
/// </summary>
internal interface ITomlFormat
{
    /// <summary>
    /// Parses Toml into maps, lists, strings, integers, floats and booleans; dates and times become ISO 8601 strings.
    /// </summary>
    /// <param name="text">The Toml text.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ScriptException">A <c>ParseError</c> with the line and column in its data.</exception>
    ScriptValue Parse(string text);

    /// <summary>
    /// Writes a map as Toml.
    /// </summary>
    /// <param name="value">The map (or record).</param>
    /// <param name="keyStyle">A member of <c>KeyStyle</c>, or <see langword="null" /> for as written.</param>
    /// <returns>The Toml text.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> when the value is not a map or contains null, which Toml cannot hold.</exception>
    string Serialize(ScriptValue value, EnumerationMember? keyStyle = null);
}

/// <summary>
/// The Toml implementation on Tomlyn.
/// </summary>
internal sealed class TomlFormat : ITomlFormat
{
    private readonly IDataNormalizer normalizer = new DataNormalizer();

    /// <inheritdoc />
    public ScriptValue Parse(string text)
    {
        try
        {
            return Convert(Toml.ToModel(text));
        }
        catch (TomlException exception)
        {
            string where = exception.Diagnostics.Count > 0 ? $" at line {exception.Diagnostics[0].Span.Start.Line + 1}, column {exception.Diagnostics[0].Span.Start.Column + 1}" : string.Empty;
            MapValue data = exception.Diagnostics.Count > 0
                ? MapValue.Of([new("line", exception.Diagnostics[0].Span.Start.Line + 1), new("column", exception.Diagnostics[0].Span.Start.Column + 1)])
                : new MapValue();
            throw ScriptException.ParseError($"Invalid Toml{where}: {exception.Message}", data);
        }
    }

    /// <inheritdoc />
    public string Serialize(ScriptValue value, EnumerationMember? keyStyle = null)
    {
        ScriptValue plain = normalizer.Normalize(value, keyStyle, "Toml");
        if (plain is not MapValue map)
        {
            throw ScriptException.TypeError($"A Toml document is a map but the value is {value.TypeName}");
        }

        return Toml.FromModel(ToModel(map));
    }

    private ScriptValue Convert(object? value)
        => value switch
        {
            TomlTable table => MapValue.Of(table.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, Convert(entry.Value)))),
            TomlTableArray tables => ListValue.Of(tables.Select(Convert)),
            TomlArray array => ListValue.Of(array.Select(Convert)),
            string text => new StringValue(text),
            bool boolean => BooleanValue.Of(boolean),
            long integerValue => new IntegerValue(integerValue),
            int small => new IntegerValue(small),
            double number => new FloatValue(number),
            TomlDateTime moment => new StringValue(moment.ToString()),
            null => NullValue.Instance,
            _ => new StringValue(System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty),
        };

    private object ToModel(ScriptValue value)
    {
        switch (value)
        {
            case MapValue map:
                TomlTable table = [];
                foreach (KeyValuePair<string, ScriptValue> entry in map.Entries)
                {
                    table[entry.Key] = ToModel(entry.Value);
                }

                return table;
            case ListValue list when list.Items.Count > 0 && list.Items.All(item => item is MapValue):
                TomlTableArray tables = [];
                foreach (ScriptValue item in list.Items)
                {
                    tables.Add((TomlTable)ToModel(item));
                }

                return tables;
            case ListValue list:
                TomlArray array = [];
                foreach (ScriptValue item in list.Items)
                {
                    array.Add(ToModel(item));
                }

                return array;
            case StringValue text:
                return text.Text;
            case BooleanValue boolean:
                return boolean.Value;
            case IntegerValue integerValue:
                return integerValue.Value;
            case FloatValue number:
                return number.Value;
            default:
                throw ScriptException.TypeError("Toml cannot hold null");
        }
    }
}
