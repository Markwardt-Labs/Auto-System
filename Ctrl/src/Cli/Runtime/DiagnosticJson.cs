namespace Markwardt.ControlScript;

/// <summary>
/// Reads the diagnostics that the runtime encodes in protocol results back into <see cref="Diagnostic" /> values.
/// </summary>
internal static class DiagnosticJson
{
    extension(JsonNode? node)
    {
        /// <summary>
        /// Decodes an array of encoded diagnostics.
        /// </summary>
        /// <returns>The diagnostics, empty when the node is not an array.</returns>
        public IReadOnlyList<Diagnostic> ToDiagnostics()
            => node is JsonArray array ? [.. array.OfType<JsonObject>().Select(Decode)] : [];
    }

    private static Diagnostic Decode(JsonObject item)
        => new()
        {
            Code = Text(item, "code"),
            Severity = Text(item, "severity") == "warning" ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error,
            Message = Text(item, "message"),
            Span = Span(item, Text(item, "file")),
            Hint = item["hint"]?.GetValueKind() == JsonValueKind.String ? Text(item, "hint") : null,
            Fixes = [.. (item["fixes"] as JsonArray ?? []).OfType<JsonObject>().Select(fix => new DiagnosticFix
            {
                Description = Text(fix, "description"),
                Edits = [.. (fix["edits"] as JsonArray ?? []).OfType<JsonObject>().Select(edit => new TextEdit { Span = Span(edit, Text(item, "file")), NewText = Text(edit, "newText") })],
            })],
        };

    private static SourceSpan Span(JsonObject item, string file)
    {
        int line = Number(item, "line", 1);
        int column = Number(item, "column", 1);
        return new SourceSpan
        {
            File = file,
            Start = new SourceLocation { Line = line, Column = column, Offset = 0 },
            End = new SourceLocation { Line = Number(item, "endLine", line), Column = Number(item, "endColumn", column), Offset = 0 },
        };
    }

    private static int Number(JsonObject item, string name, int fallback)
        => item[name] is JsonValue value && value.TryGetValue(out int number) ? number : fallback;

    private static string Text(JsonObject item, string name)
        => item[name] is JsonValue value && value.TryGetValue(out string? text) ? text : string.Empty;
}
