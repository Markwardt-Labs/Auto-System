namespace Markwardt.ControlScript;

/// <summary>
/// The text parts of the <c>Json</c>, <c>Yaml</c>, <c>Toml</c>, <c>Csv</c> and <c>Xml</c> namespaces. The <c>ReadFile</c> and <c>WriteFile</c> functions need the file system and are registered by the host libraries.
/// </summary>
/// <param name="json">The Json format.</param>
/// <param name="yaml">The Yaml format.</param>
/// <param name="toml">The Toml format.</param>
/// <param name="csv">The Csv format.</param>
/// <param name="xml">The Xml format.</param>
internal sealed class DataFormatLibrary(IJsonFormat json, IYamlFormat yaml, ITomlFormat toml, ICsvFormat csv, IXmlFormat xml) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.FunctionSlot("Json", "Parse(text)", "Parses Json text.", arguments => json.Parse(arguments.Text(0)));
        registry.FunctionSlot("Json", "Serialize(value, indentation = null, keyStyle: KeyStyle = KeyStyle.AsWritten)", "Writes a value as Json.", arguments => json.Serialize(arguments[0], Indentation(arguments, 1), arguments.Member(2, BuiltinEnumerations.KeyStyle)));
        registry.FunctionSlot("Yaml", "Parse(text)", "Parses Yaml text.", arguments => yaml.Parse(arguments.Text(0)));
        registry.FunctionSlot("Yaml", "Serialize(value, keyStyle: KeyStyle = KeyStyle.AsWritten)", "Writes a value as Yaml.", arguments => yaml.Serialize(arguments[0], arguments.Member(1, BuiltinEnumerations.KeyStyle)));
        registry.FunctionSlot("Toml", "Parse(text)", "Parses Toml text.", arguments => toml.Parse(arguments.Text(0)));
        registry.FunctionSlot("Toml", "Serialize(value, keyStyle: KeyStyle = KeyStyle.AsWritten)", "Writes a map as Toml.", arguments => toml.Serialize(arguments[0], arguments.Member(1, BuiltinEnumerations.KeyStyle)));
        registry.FunctionSlot("Csv", "Parse(text, delimiter = \",\", hasHeader = true)", "Parses Csv text into a list of maps or lists.", arguments => csv.Parse(arguments.Text(0), arguments.Text(1), arguments.Condition(2)));
        registry.FunctionSlot("Csv", "Serialize(rows, delimiter = \",\", columns = null)", "Writes a list of maps or lists as Csv.", arguments => csv.Serialize(arguments[0], arguments.Text(1), arguments.IsNull(2) ? null : [.. arguments.As<ListValue>(2).Items.Select(column => column.ToText())]));
        registry.FunctionSlot("Xml", "Parse(text)", "Parses Xml text into an XmlElement record.", arguments => xml.Parse(arguments.Text(0)));
        registry.FunctionSlot("Xml", "Serialize(element, indentation = 2)", "Writes an XmlElement as Xml text.", arguments => xml.Serialize(arguments[0], Indentation(arguments, 1)));
        registry.FunctionSlot("Xml", "FindAll(element, name)", "Every descendant element with the name.", arguments => ListValue.Of(xml.FindAll(arguments.As<RecordValue>(0), arguments.Text(1))));
    }

    private int? Indentation(BoundArguments arguments, int index)
    {
        long? indentation = arguments.OptionalInteger(index);
        return indentation is < 0 or > 16 ? throw ScriptException.ValueError("The indentation must be from 0 to 16") : (int?)indentation;
    }
}
