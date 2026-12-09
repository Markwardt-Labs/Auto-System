namespace Markwardt.ControlScript;

/// <summary>
/// Reads and writes Xml as <c>XmlElement</c> records.
/// </summary>
internal interface IXmlFormat
{
    /// <summary>
    /// Parses an Xml document into its root <c>XmlElement</c>; DTDs are refused.
    /// </summary>
    /// <param name="text">The Xml text.</param>
    /// <returns>The root element.</returns>
    /// <exception cref="ScriptException">A <c>ParseError</c> with the line and column in its data.</exception>
    RecordValue Parse(string text);

    /// <summary>
    /// Writes an element (an <c>XmlElement</c> record or a map with the same keys) as Xml without a declaration.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="indentation">The spaces per level, or <see langword="null" /> or 0 for one line.</param>
    /// <returns>The Xml text.</returns>
    string Serialize(ScriptValue element, int? indentation = 2);

    /// <summary>
    /// Finds every descendant element with a name.
    /// </summary>
    /// <param name="element">The element to search below.</param>
    /// <param name="name">The element name.</param>
    /// <returns>The matching elements in document order.</returns>
    IReadOnlyList<RecordValue> FindAll(RecordValue element, string name);
}

/// <summary>
/// The Xml implementation on <c>System.Xml.Linq</c>.
/// </summary>
internal sealed class XmlFormat : IXmlFormat
{
    /// <inheritdoc />
    public RecordValue Parse(string text)
    {
        try
        {
            using StringReader reader = new(text);
            using System.Xml.XmlReader xml = System.Xml.XmlReader.Create(reader, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit });
            XDocument document = XDocument.Load(xml, LoadOptions.None);
            return Convert(document.Root ?? throw ScriptException.ParseError("The Xml document has no root element"));
        }
        catch (System.Xml.XmlException exception)
        {
            throw ScriptException.ParseError($"Invalid Xml at line {exception.LineNumber}, column {exception.LinePosition}: {exception.Message}", MapValue.Of([new("line", exception.LineNumber), new("column", exception.LinePosition)]));
        }
    }

    /// <inheritdoc />
    public string Serialize(ScriptValue element, int? indentation = 2)
    {
        StringBuilder builder = new();
        System.Xml.XmlWriterSettings settings = new()
        {
            OmitXmlDeclaration = true,
            Indent = indentation is > 0,
            IndentChars = new string(' ', (int)Math.Clamp(indentation ?? 0, 0, 16)),
            NewLineChars = "\n",
        };

        using (System.Xml.XmlWriter writer = System.Xml.XmlWriter.Create(builder, settings))
        {
            Build(element).WriteTo(writer);
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public IReadOnlyList<RecordValue> FindAll(RecordValue element, string name)
    {
        List<RecordValue> found = [];
        foreach (ScriptValue child in ((ListValue)element.Get("Children")).Items)
        {
            RecordValue record = (RecordValue)child;
            if (((StringValue)record.Get("Name")).Text == name)
            {
                found.Add(record);
            }

            found.AddRange(FindAll(record, name));
        }

        return found;
    }

    private RecordValue Convert(XElement element)
    {
        MapValue attributes = new();
        foreach (XAttribute attribute in element.Attributes().Where(candidate => !candidate.IsNamespaceDeclaration))
        {
            attributes.Entries[Name(attribute.Name, element)] = new StringValue(attribute.Value);
        }

        string text = string.Concat(element.Nodes().OfType<XText>().Select(node => node.Value));
        List<ScriptValue> children = [.. element.Elements().Select(child => (ScriptValue)Convert(child))];
        return BuiltinRecords.XmlElement.Create([new StringValue(Name(element.Name, element)), attributes, new StringValue(children.Count > 0 ? text.Trim() : text), ListValue.Of(children)], []);
    }

    private string Name(XName name, XElement context)
    {
        string? prefix = name.Namespace == XNamespace.None ? null : context.GetPrefixOfNamespace(name.Namespace);
        return string.IsNullOrEmpty(prefix) ? name.LocalName : $"{prefix}:{name.LocalName}";
    }

    private XElement Build(ScriptValue value)
    {
        ScriptException.EnsureStack();
        MapValue map = value switch
        {
            RecordValue record when ReferenceEquals(record.Type, BuiltinRecords.XmlElement) => record.ToMap(),
            MapValue source => source,
            _ => throw ScriptException.TypeError($"An Xml element is an XmlElement record or a Map but the value is {value.TypeName}"),
        };

        try
        {
            XElement element = new(System.Xml.XmlConvert.VerifyName(map.Get("Name") is StringValue name ? name.Text : throw ScriptException.ValueError("An Xml element needs a Name")));
            if (map.Get("Attributes") is MapValue attributes)
            {
                foreach (KeyValuePair<string, ScriptValue> attribute in attributes.Entries)
                {
                    element.SetAttributeValue(System.Xml.XmlConvert.VerifyName(attribute.Key), attribute.Value.ToText());
                }
            }

            if (map.Get("Text") is StringValue text && text.Text.Length > 0)
            {
                element.Add(new XText(text.Text));
            }

            if (map.Get("Children") is ListValue children)
            {
                foreach (ScriptValue child in children.Items)
                {
                    element.Add(Build(child));
                }
            }

            return element;
        }
        catch (System.Xml.XmlException exception)
        {
            throw ScriptException.ValueError($"Invalid Xml name: {exception.Message}");
        }
    }
}
