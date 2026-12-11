namespace Markwardt.ControlScript;

/// <summary>
/// Reads and writes Json text.
/// </summary>
internal interface IJsonFormat
{
    /// <summary>
    /// Parses Json into maps, lists, strings, integers (numbers without fraction or exponent), floats, booleans and null.
    /// </summary>
    /// <param name="text">The Json text.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ScriptException">A <c>ParseError</c> with the line and column in its data.</exception>
    ScriptValue Parse(string text);

    /// <summary>
    /// Writes a value as Json.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="indentation">The spaces per level, or <see langword="null" /> for compact output.</param>
    /// <param name="keyStyle">A member of <c>KeyStyle</c>, or <see langword="null" /> for as written.</param>
    /// <returns>The Json text.</returns>
    string Serialize(ScriptValue value, int? indentation = null, EnumerationMember? keyStyle = null);
}

/// <summary>
/// The Json implementation on <c>System.Text.Json</c>.
/// </summary>
internal sealed class JsonFormat : IJsonFormat
{
    private readonly IDataNormalizer normalizer = new DataNormalizer();

    /// <inheritdoc />
    public ScriptValue Parse(string text)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 256 });
            return Convert(document.RootElement);
        }
        catch (JsonException exception)
        {
            long line = (exception.LineNumber ?? 0) + 1;
            long column = (exception.BytePositionInLine ?? 0) + 1;
            throw ScriptException.ParseError($"Invalid Json at line {line}, column {column}: {exception.Message}", MapValue.Of([new("line", line), new("column", column)]));
        }
    }

    /// <inheritdoc />
    public string Serialize(ScriptValue value, int? indentation = null, EnumerationMember? keyStyle = null)
    {
        ScriptValue plain = normalizer.Normalize(value, keyStyle, "Json");
        using MemoryStream stream = new();
        JsonWriterOptions options = new()
        {
            Indented = indentation is > 0,
            IndentSize = Math.Clamp(indentation ?? 2, 1, 127),
            NewLine = "\n",
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        using (Utf8JsonWriter writer = new(stream, options))
        {
            Write(writer, plain);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private ScriptValue Convert(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                MapValue map = new();
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    map.Entries[property.Name] = Convert(property.Value);
                }

                return map;
            case JsonValueKind.Array:
                return ListValue.Of(element.EnumerateArray().Select(Convert));
            case JsonValueKind.String:
                return new TextValue(element.GetString()!);
            case JsonValueKind.True:
                return ConditionValue.True;
            case JsonValueKind.False:
                return ConditionValue.False;
            case JsonValueKind.Number:
                string raw = element.GetRawText();
                bool isWhole = raw.AsSpan().IndexOfAny('.', 'e', 'E') < 0;
                return isWhole && element.TryGetInt64(out long integer) ? new IntegerValue(integer) : new NumberValue(element.GetDouble());
            default:
                return NullValue.Instance;
        }
    }

    private void Write(Utf8JsonWriter writer, ScriptValue value)
    {
        switch (value)
        {
            case NullValue:
                writer.WriteNullValue();
                break;
            case ConditionValue boolean:
                writer.WriteBooleanValue(boolean.Value);
                break;
            case IntegerValue integer:
                writer.WriteNumberValue(integer.Value);
                break;
            case NumberValue number:
                writer.WriteRawValue(NumberValue.Format(number.Value));
                break;
            case TextValue text:
                writer.WriteStringValue(text.Text);
                break;
            case ListValue list:
                writer.WriteStartArray();
                foreach (ScriptValue item in list.Items)
                {
                    Write(writer, item);
                }

                writer.WriteEndArray();
                break;
            case MapValue map:
                writer.WriteStartObject();
                foreach (KeyValuePair<string, ScriptValue> entry in map.Entries)
                {
                    writer.WritePropertyName(entry.Key);
                    Write(writer, entry.Value);
                }

                writer.WriteEndObject();
                break;
            default:
                throw ScriptException.TypeError($"Cannot serialize a {value.TypeName} to Json");
        }
    }
}
