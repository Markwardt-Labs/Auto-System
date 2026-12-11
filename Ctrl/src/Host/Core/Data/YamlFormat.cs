namespace Markwardt.ControlScript;

/// <summary>
/// Reads and writes Yaml text.
/// </summary>
internal interface IYamlFormat
{
    /// <summary>
    /// Parses the first Yaml document into maps, lists, strings, integers, floats, booleans and null; plain scalars are typed like the Yaml core schema.
    /// </summary>
    /// <param name="text">The Yaml text.</param>
    /// <returns>The value (null for an empty document).</returns>
    /// <exception cref="ScriptException">A <c>ParseError</c> with the line and column in its data.</exception>
    ScriptValue Parse(string text);

    /// <summary>
    /// Writes a value as block-style Yaml.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="keyStyle">A member of <c>KeyStyle</c>, or <see langword="null" /> for as written.</param>
    /// <returns>The Yaml text.</returns>
    string Serialize(ScriptValue value, EnumerationMember? keyStyle = null);
}

/// <summary>
/// The Yaml implementation: YamlDotNet's representation model for reading and a small block emitter for writing.
/// </summary>
internal sealed class YamlFormat : IYamlFormat
{
    private readonly IDataNormalizer normalizer = new DataNormalizer();
    private readonly Regex integer = new(@"^[-+]?[0-9]+$", RegexOptions.CultureInvariant);
    private readonly Regex floating = new(@"^[-+]?(\.[0-9]+|[0-9]+(\.[0-9]*)?)([eE][-+]?[0-9]+)?$", RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public ScriptValue Parse(string text)
    {
        YamlStream stream = [];
        try
        {
            stream.Load(new StringReader(text));
        }
        catch (YamlException exception)
        {
            long line = exception.Start.Line;
            long column = exception.Start.Column;
            throw ScriptException.ParseError($"Invalid Yaml at line {line}, column {column}: {exception.Message}", MapValue.Of([new("line", line), new("column", column)]));
        }
        catch (InvalidOperationException exception)
        {
            throw ScriptException.ParseError($"Invalid Yaml: {exception.Message}");
        }

        return stream.Documents.Count == 0 ? NullValue.Instance : Convert(stream.Documents[0].RootNode, 0);
    }

    /// <inheritdoc />
    public string Serialize(ScriptValue value, EnumerationMember? keyStyle = null)
    {
        StringBuilder builder = new();
        ScriptValue plain = normalizer.Normalize(value, keyStyle, "Yaml");
        if (IsCollection(plain) && !IsEmpty(plain))
        {
            WriteBlock(builder, plain, 0);
        }
        else
        {
            builder.Append(Inline(plain)).Append('\n');
        }

        return builder.ToString();
    }

    private ScriptValue Convert(YamlNode node, int depth)
    {
        if (depth > 200)
        {
            throw ScriptException.ParseError("The Yaml document is nested too deeply");
        }

        switch (node)
        {
            case YamlScalarNode scalar:
                return Scalar(scalar);
            case YamlSequenceNode sequence:
                return ListValue.Of(sequence.Children.Select(child => Convert(child, depth + 1)));
            case YamlMappingNode mapping:
                MapValue map = new();
                foreach (KeyValuePair<YamlNode, YamlNode> entry in mapping.Children)
                {
                    string key = entry.Key is YamlScalarNode keyScalar ? (keyScalar.Value ?? string.Empty) : throw ScriptException.ParseError("A Yaml mapping key must be a scalar");
                    map.Entries[key] = Convert(entry.Value, depth + 1);
                }

                return map;
            default:
                return NullValue.Instance;
        }
    }

    private ScriptValue Scalar(YamlScalarNode scalar)
    {
        string text = scalar.Value ?? string.Empty;
        if (scalar.Style != ScalarStyle.Plain || (!scalar.Tag.IsEmpty && scalar.Tag.Value == "tag:yaml.org,2002:str"))
        {
            return new TextValue(text);
        }

        return Resolve(text);
    }

    private ScriptValue Resolve(string text)
    {
        switch (text)
        {
            case "" or "~" or "null" or "Null" or "NULL":
                return NullValue.Instance;
            case "true" or "True" or "TRUE":
                return ConditionValue.True;
            case "false" or "False" or "FALSE":
                return ConditionValue.False;
            case ".inf" or ".Inf" or ".INF" or "+.inf":
                return new NumberValue(double.PositiveInfinity);
            case "-.inf" or "-.Inf" or "-.INF":
                return new NumberValue(double.NegativeInfinity);
            case ".nan" or ".NaN" or ".NAN":
                return new NumberValue(double.NaN);
        }

        if (integer.IsMatch(text))
        {
            return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole) ? new IntegerValue(whole) : new NumberValue(double.Parse(text, CultureInfo.InvariantCulture));
        }

        if (text.StartsWith("0x", StringComparison.Ordinal) && long.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hexadecimal))
        {
            return new IntegerValue(hexadecimal);
        }

        if (text.StartsWith("0o", StringComparison.Ordinal) && text.Length > 2 && text.Skip(2).All(character => character is >= '0' and <= '7'))
        {
            return new IntegerValue(System.Convert.ToInt64(text[2..], 8));
        }

        return floating.IsMatch(text) ? new NumberValue(double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture)) : new TextValue(text);
    }

    private bool IsCollection(ScriptValue value)
        => value is ListValue or MapValue;

    private bool IsEmpty(ScriptValue value)
        => value is ListValue { Count: 0 } or MapValue { Count: 0 };

    private string Inline(ScriptValue value)
        => value switch
        {
            NullValue => "null",
            ConditionValue boolean => boolean.Value ? "true" : "false",
            IntegerValue integerValue => integerValue.Value.ToString(CultureInfo.InvariantCulture),
            NumberValue number => double.IsNaN(number.Value) ? ".nan" : double.IsInfinity(number.Value) ? (number.Value > 0 ? ".inf" : "-.inf") : NumberValue.Format(number.Value),
            TextValue text => Text(text.Text),
            ListValue => "[]",
            _ => "{}",
        };

    private string Text(string text)
    {
        bool plain = text.Length > 0
            && !char.IsWhiteSpace(text[0])
            && !char.IsWhiteSpace(text[^1])
            && !"-?:,[]{}#&*!|>'\"%@`".Contains(text[0], StringComparison.Ordinal)
            && !text.Contains(": ", StringComparison.Ordinal)
            && !text.Contains(" #", StringComparison.Ordinal)
            && !text.EndsWith(':')
            && !text.Any(char.IsControl)
            && Resolve(text) is TextValue;
        return plain ? text : TextValue.Quote(text).Replace("\\{", "{", StringComparison.Ordinal).Replace("\\}", "}", StringComparison.Ordinal);
    }

    private void WriteBlock(StringBuilder builder, ScriptValue value, int indent)
    {
        string padding = new(' ', indent);
        if (value is MapValue map)
        {
            foreach (KeyValuePair<string, ScriptValue> entry in map.Entries)
            {
                builder.Append(padding).Append(Text(entry.Key)).Append(':');
                WriteChild(builder, entry.Value, indent, false);
            }
        }
        else
        {
            foreach (ScriptValue item in ((ListValue)value).Items)
            {
                builder.Append(padding).Append('-');
                WriteChild(builder, item, indent, true);
            }
        }
    }

    private void WriteChild(StringBuilder builder, ScriptValue child, int indent, bool inSequence)
    {
        if (!IsCollection(child) || IsEmpty(child))
        {
            builder.Append(' ').Append(Inline(child)).Append('\n');
            return;
        }

        if (inSequence)
        {
            StringBuilder nested = new();
            WriteBlock(nested, child, indent + 2);
            builder.Append(' ').Append(nested.ToString(), indent + 2, nested.Length - indent - 2);
            return;
        }

        builder.Append('\n');
        WriteBlock(builder, child, child is ListValue ? indent : indent + 2);
    }
}
