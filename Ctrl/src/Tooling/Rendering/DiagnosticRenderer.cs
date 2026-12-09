namespace Markwardt.ControlScript;

/// <summary>
/// Renders diagnostics in the human, compact and JSON formats of the command line.
/// </summary>
internal interface IDiagnosticRenderer
{
    /// <summary>
    /// Renders a report.
    /// </summary>
    /// <param name="report">The diagnostics and the context to show them in.</param>
    /// <param name="format">The output format.</param>
    /// <returns>The text to print, without a trailing newline.</returns>
    string Render(DiagnosticReport report, OutputFormat format);
}

/// <inheritdoc />
internal sealed class DiagnosticRenderer : IDiagnosticRenderer
{
    /// <inheritdoc />
    public string Render(DiagnosticReport report, OutputFormat format)
        => format switch
        {
            OutputFormat.Json => RenderJson(report),
            OutputFormat.Compact => RenderCompact(report),
            _ => RenderHuman(report),
        };

    private string Path(DiagnosticReport report, string file)
        => report.RelativeTo is { } root && file.StartsWith(root.TrimEnd('/') + "/", StringComparison.Ordinal) ? file[(root.TrimEnd('/').Length + 1)..] : file;

    private string Severity(Diagnostic diagnostic)
        => diagnostic.Severity == DiagnosticSeverity.Error ? "error" : "warning";

    private string RenderCompact(DiagnosticReport report)
    {
        if (report.Diagnostics.Count == 0)
        {
            return "ok";
        }

        StringBuilder builder = new();
        foreach (Diagnostic diagnostic in report.Diagnostics)
        {
            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(Path(report, diagnostic.Span.File)).Append(':').Append(diagnostic.Span.Line).Append(':').Append(diagnostic.Span.Column);
            builder.Append(' ').Append(diagnostic.Code).Append(' ').Append(diagnostic.Message);
            if (diagnostic.Fixes.Count > 0)
            {
                builder.Append(" | fix: ").Append(FixText(diagnostic.Fixes[0]));
            }
            else if (diagnostic.Hint is { } hint)
            {
                builder.Append(" | hint: ").Append(hint);
            }
        }

        return builder.ToString();
    }

    private string FixText(DiagnosticFix fix)
        => (fix.Edits.Count == 1 ? fix.Edits[0].NewText : fix.Description).Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);

    private string RenderHuman(DiagnosticReport report)
    {
        if (report.Diagnostics.Count == 0)
        {
            return "ok";
        }

        StringBuilder builder = new();
        foreach (Diagnostic diagnostic in report.Diagnostics)
        {
            builder.Append(Path(report, diagnostic.Span.File)).Append(':').Append(diagnostic.Span.Line).Append(':').Append(diagnostic.Span.Column);
            builder.Append(": ").Append(Severity(diagnostic)).Append(' ').Append(diagnostic.Code).Append(": ").Append(diagnostic.Message).Append('\n');
            if (report.Sources.TryGetValue(diagnostic.Span.File, out string? text))
            {
                string[] lines = text.Split('\n');
                if (diagnostic.Span.Line >= 1 && diagnostic.Span.Line <= lines.Length)
                {
                    string line = lines[diagnostic.Span.Line - 1].TrimEnd('\r');
                    string number = diagnostic.Span.Line.ToString(CultureInfo.InvariantCulture);
                    int width = diagnostic.Span.EndLine == diagnostic.Span.Line ? Math.Max(1, diagnostic.Span.EndColumn - diagnostic.Span.Column) : Math.Max(1, line.Length - diagnostic.Span.Column + 1);
                    builder.Append(' ').Append(number).Append(" | ").Append(line).Append('\n');
                    builder.Append(' ').Append(new string(' ', number.Length)).Append(" | ").Append(new string(' ', Math.Max(0, diagnostic.Span.Column - 1))).Append(new string('^', width)).Append('\n');
                }
            }

            if (diagnostic.Hint is { } hint)
            {
                builder.Append("  hint: ").Append(hint).Append('\n');
            }

            foreach (DiagnosticFix fix in diagnostic.Fixes)
            {
                builder.Append("  fix: ").Append(fix.Description).Append('\n');
            }
        }

        int errors = report.Diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        int warnings = report.Diagnostics.Count - errors;
        builder.Append(errors).Append(errors == 1 ? " error, " : " errors, ").Append(warnings).Append(warnings == 1 ? " warning" : " warnings");
        return builder.ToString();
    }

    private string RenderJson(DiagnosticReport report)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteString("file", report.File);
            writer.WriteBoolean("ok", report.Ok);
            writer.WritePropertyName("diagnostics");
            writer.WriteStartArray();
            foreach (Diagnostic diagnostic in report.Diagnostics)
            {
                WriteDiagnostic(writer, diagnostic);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private void WriteDiagnostic(Utf8JsonWriter writer, Diagnostic diagnostic)
    {
        writer.WriteStartObject();
        writer.WriteString("code", diagnostic.Code);
        writer.WriteString("severity", Severity(diagnostic));
        writer.WriteString("message", diagnostic.Message);
        writer.WriteString("file", diagnostic.Span.File);
        WriteSpan(writer, diagnostic.Span);
        if (diagnostic.Hint is null)
        {
            writer.WriteNull("hint");
        }
        else
        {
            writer.WriteString("hint", diagnostic.Hint);
        }

        writer.WritePropertyName("fixes");
        writer.WriteStartArray();
        foreach (DiagnosticFix fix in diagnostic.Fixes)
        {
            writer.WriteStartObject();
            writer.WriteString("description", fix.Description);
            writer.WritePropertyName("edits");
            writer.WriteStartArray();
            foreach (TextEdit edit in fix.Edits)
            {
                writer.WriteStartObject();
                WriteSpan(writer, edit.Span);
                writer.WriteString("newText", edit.NewText);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private void WriteSpan(Utf8JsonWriter writer, SourceSpan span)
    {
        writer.WriteNumber("line", span.Line);
        writer.WriteNumber("column", span.Column);
        writer.WriteNumber("endLine", span.EndLine);
        writer.WriteNumber("endColumn", span.EndColumn);
    }
}
