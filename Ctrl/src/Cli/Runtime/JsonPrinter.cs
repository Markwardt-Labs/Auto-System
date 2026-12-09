namespace Markwardt.ControlScript;

/// <summary>
/// Prints JSON values to a text writer.
/// </summary>
internal interface IJsonPrinter
{
    /// <summary>
    /// Prints a value as indented JSON followed by a newline.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The value, null for JSON <c>null</c>.</param>
    void Indented(TextWriter writer, JsonNode? value);

    /// <summary>
    /// Prints a value as one line of JSON followed by a newline.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The value, null for JSON <c>null</c>.</param>
    void Line(TextWriter writer, JsonNode? value);

    /// <summary>
    /// Serializes a value as one line of JSON.
    /// </summary>
    /// <param name="value">The value, null for JSON <c>null</c>.</param>
    /// <returns>The JSON text.</returns>
    string Text(JsonNode? value);
}

/// <inheritdoc />
internal sealed class JsonPrinter : IJsonPrinter
{
    private readonly JsonSerializerOptions compact = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly JsonSerializerOptions indented = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc />
    public void Indented(TextWriter writer, JsonNode? value)
        => writer.WriteLine(value is null ? "null" : value.ToJsonString(indented));

    /// <inheritdoc />
    public void Line(TextWriter writer, JsonNode? value)
        => writer.WriteLine(Text(value));

    /// <inheritdoc />
    public string Text(JsonNode? value)
        => value is null ? "null" : value.ToJsonString(compact);
}
