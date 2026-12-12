namespace Markwardt.ControlScript;

/// <summary>
/// The file helpers of the data formats (<c>Json.ReadFile</c>, <c>Yaml.WriteFile</c>, ...) and <c>Hash.ComputeFile</c>.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="files">The file operations.</param>
/// <param name="json">The Json format.</param>
/// <param name="yaml">The Yaml format.</param>
/// <param name="toml">The Toml format.</param>
/// <param name="csv">The Csv format.</param>
/// <param name="xml">The Xml format.</param>
internal sealed class FileDataLibrary(IInstanceContextAccessor accessor, IFileOperations files, IJsonFormat json, IYamlFormat yaml, ITomlFormat toml, ICsvFormat csv, IXmlFormat xml) : IBuiltinLibrary
{
    private string Resolve(string path)
    {
        string full = Path.GetFullPath(path, accessor.Current.WorkingDirectory);
        return full.Length > 1 ? full.TrimEnd('/') : full;
    }

    private async ValueTask<string> Read(BoundArguments arguments, CancellationToken cancellation = default)
    {
        string path = Resolve(arguments.Text(0));
        accessor.Current.Permissions.RequireRead(path, "Reading");
        return await files.ReadText(path, cancellation);
    }

    private async ValueTask<ScriptValue> Write(BoundArguments arguments, string text, CancellationToken cancellation = default)
    {
        string path = Resolve(arguments.Text(0));
        accessor.Current.Permissions.RequireWrite(path, "Writing");
        await files.WriteBytes(path, Encoding.UTF8.GetBytes(text), cancellation);
        return NullValue.Instance;
    }

    private ScriptValue Parse(Func<string, ScriptValue> parser, string text, string path)
    {
        try
        {
            return parser(text);
        }
        catch (ScriptException exception) when (exception.Error.Kind.Name == "ParseError")
        {
            throw ScriptException.ParseError($"{path}: {exception.Message}", exception.Error.Data);
        }
    }

    private int? Indentation(BoundArguments arguments, int index)
    {
        long? indentation = arguments.OptionalInteger(index);
        return indentation is < 0 or > 16 ? throw ScriptException.ValueError("The indentation must be from 0 to 16") : (int?)indentation;
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.FunctionTaskSlot("Json", "ReadFile(path)", "Reads and parses a Json file.", async (arguments, cancellation) => Parse(json.Parse, await Read(arguments, cancellation), arguments.Text(0)), true, "ReadFiles");
        registry.FunctionTaskSlot("Json", "WriteFile(path, value, indentation = 2, keyStyle = KeyStyle.AsWritten)", "Writes a value as a Json file.", async (arguments, cancellation) =>
            await Write(arguments, json.Serialize(arguments[1], Indentation(arguments, 2), arguments.Member(3, BuiltinEnumerations.KeyStyle)) + "\n", cancellation), true, "WriteFiles");
        registry.FunctionTaskSlot("Yaml", "ReadFile(path)", "Reads and parses a Yaml file.", async (arguments, cancellation) => Parse(yaml.Parse, await Read(arguments, cancellation), arguments.Text(0)), true, "ReadFiles");
        registry.FunctionTaskSlot("Yaml", "WriteFile(path, value, keyStyle = KeyStyle.AsWritten)", "Writes a value as a Yaml file.", async (arguments, cancellation) =>
            await Write(arguments, yaml.Serialize(arguments[1], arguments.Member(2, BuiltinEnumerations.KeyStyle)), cancellation), true, "WriteFiles");
        registry.FunctionTaskSlot("Toml", "ReadFile(path)", "Reads and parses a Toml file.", async (arguments, cancellation) => Parse(toml.Parse, await Read(arguments, cancellation), arguments.Text(0)), true, "ReadFiles");
        registry.FunctionTaskSlot("Toml", "WriteFile(path, value, keyStyle = KeyStyle.AsWritten)", "Writes a map as a Toml file.", async (arguments, cancellation) =>
            await Write(arguments, toml.Serialize(arguments[1], arguments.Member(2, BuiltinEnumerations.KeyStyle)), cancellation), true, "WriteFiles");
        registry.FunctionTaskSlot("Csv", "ReadFile(path, delimiter = \",\", hasHeader = true)", "Reads and parses a Csv file.", async (arguments, cancellation) =>
            Parse(text => csv.Parse(text, arguments.Text(1), arguments.Condition(2)), await Read(arguments, cancellation), arguments.Text(0)), true, "ReadFiles");
        registry.FunctionTaskSlot("Csv", "WriteFile(path, rows, delimiter = \",\", columns = null)", "Writes a list of maps or lists as a Csv file.", async (arguments, cancellation) =>
            await Write(arguments, csv.Serialize(arguments[1], arguments.Text(2), arguments.IsNull(3) ? null : [.. arguments.As<ListValue>(3).Items.Select(column => column.ToText())]), cancellation), true, "WriteFiles");
        registry.FunctionTaskSlot("Xml", "ReadFile(path)", "Reads and parses an Xml file.", async (arguments, cancellation) => Parse(xml.Parse, await Read(arguments, cancellation), arguments.Text(0)), true, "ReadFiles");
        registry.FunctionTaskSlot("Xml", "WriteFile(path, element)", "Writes an XmlElement as an Xml file.", async (arguments, cancellation) =>
            await Write(arguments, xml.Serialize(arguments[1], null), cancellation), true, "WriteFiles");
        registry.FunctionTaskSlot("Hash", "ComputeFile(path, algorithm = HashAlgorithm.Sha256)", "The lowercase hexadecimal digest of a file.", async (arguments, cancellation) =>
        {
            string path = Resolve(arguments.Text(0));
            accessor.Current.Permissions.RequireRead(path, "Hashing");
            ReadOnlyMemory<byte> digest = await files.Digest(path, arguments.Member(1, BuiltinEnumerations.HashAlgorithm).Name, cancellation);
            return Convert.ToHexString(digest.Span).ToLowerInvariant();
        }, true, "ReadFiles");
    }
}
