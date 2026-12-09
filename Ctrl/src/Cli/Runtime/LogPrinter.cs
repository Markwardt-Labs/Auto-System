namespace Markwardt.ControlScript;

/// <summary>
/// Formats log entries, as received from the protocol, for the terminal, and drops entries that were already printed.
/// </summary>
internal interface ILogPrinter
{
    /// <summary>
    /// Formats an entry in the chosen output format.
    /// </summary>
    /// <param name="entry">The entry object of the documented log entry shape.</param>
    /// <param name="format">The output format.</param>
    /// <returns>One line, without a newline.</returns>
    string Format(JsonObject entry, OutputFormat format);

    /// <summary>
    /// Prints an entry unless an equal one was printed before.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="format">The output format.</param>
    /// <returns>Whether the entry was printed.</returns>
    bool PrintOnce(TextWriter writer, JsonObject entry, OutputFormat format);
}

/// <inheritdoc />
internal sealed class LogPrinter(IJsonPrinter json) : ILogPrinter
{
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);
    private readonly Lock gate = new();

    /// <inheritdoc />
    public string Format(JsonObject entry, OutputFormat format)
    {
        if (format == OutputFormat.Json)
        {
            return json.Text(entry);
        }

        string time = Text(entry, "time");
        string clock = DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset moment) ? moment.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) : time;
        string level = Text(entry, "level");
        string instance = Text(entry, "instance");
        string message = Text(entry, "message");
        string location = entry["file"]?.GetValueKind() == JsonValueKind.String ? $" ({Text(entry, "file")}:{Text(entry, "line")}:{Text(entry, "column")})" : string.Empty;
        string kind = entry["kind"]?.GetValueKind() == JsonValueKind.String ? $"{Text(entry, "kind")}: " : string.Empty;
        return $"{clock} {(format == OutputFormat.Human ? $"{level,-11}" : level)} {instance} {(kind + message).Untrusted()}{location}";
    }

    /// <inheritdoc />
    public bool PrintOnce(TextWriter writer, JsonObject entry, OutputFormat format)
    {
        string key = entry["sequence"] is JsonValue sequence && sequence.GetValueKind() == JsonValueKind.Number ? $"#{sequence.ToJsonString()}" : $"{Text(entry, "time")}|{Text(entry, "level")}|{Text(entry, "message")}";
        lock (gate)
        {
            if (!seen.Add(key))
            {
                return false;
            }

            writer.WriteLine(Format(entry, format));
            writer.Flush();
            return true;
        }
    }

    private string Text(JsonObject entry, string name)
        => entry[name] switch
        {
            null => string.Empty,
            JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>(),
            JsonNode node => node.ToJsonString(),
        };
}
