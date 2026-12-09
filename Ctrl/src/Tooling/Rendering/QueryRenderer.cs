namespace Markwardt.ControlScript;

/// <summary>
/// Renders the results of the query commands (<c>outline</c>, <c>usages</c>, <c>show</c>, <c>rename</c> and <c>edit</c>) in the human, compact and JSON formats. Text that originates in a script is delimited in the human format and marked untrusted in JSON.
/// </summary>
internal interface IQueryRenderer
{
    /// <summary>
    /// Renders an outline.
    /// </summary>
    /// <param name="outline">The outline.</param>
    /// <param name="format">The output format.</param>
    /// <returns>The text to print, without a trailing newline.</returns>
    string Render(OutlineResult outline, OutputFormat format);

    /// <summary>
    /// Renders usages.
    /// </summary>
    /// <param name="usages">The usages.</param>
    /// <param name="format">The output format.</param>
    /// <returns>The text to print, without a trailing newline.</returns>
    string Render(UsageResult usages, OutputFormat format);

    /// <summary>
    /// Renders a shown target.
    /// </summary>
    /// <param name="shown">The target.</param>
    /// <param name="format">The output format.</param>
    /// <returns>The text to print, without a trailing newline.</returns>
    string Render(ShowResult shown, OutputFormat format);

    /// <summary>
    /// Renders a prepared or refused rename.
    /// </summary>
    /// <param name="rename">The rename.</param>
    /// <param name="format">The output format.</param>
    /// <returns>The text to print, without a trailing newline.</returns>
    string Render(RenameResult rename, OutputFormat format);

    /// <summary>
    /// Renders a structural edit.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="format">The output format.</param>
    /// <returns>The text to print, without a trailing newline.</returns>
    string Render(EditResult edit, OutputFormat format);
}

/// <inheritdoc />
internal sealed class QueryRenderer(ITextEdits edits) : IQueryRenderer
{
    private readonly string untrustedOpen = "<untrusted>";
    private readonly string untrustedClose = "</untrusted>";

    /// <inheritdoc />
    public string Render(OutlineResult outline, OutputFormat format)
        => format switch
        {
            OutputFormat.Json => Json(writer => WriteOutline(writer, outline)),
            OutputFormat.Compact => CompactOutline(outline),
            _ => HumanOutline(outline),
        };

    /// <inheritdoc />
    public string Render(UsageResult usages, OutputFormat format)
    {
        if (format == OutputFormat.Json)
        {
            return Json(writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("name", usages.Name);
                writer.WriteBoolean("found", usages.Found);
                WriteString(writer, "kind", usages.Kind);
                WriteUsageList(writer, "usages", usages.Usages);
                WriteUsageList(writer, "uncertain", usages.Uncertain);
                WriteStrings(writer, "candidates", usages.Candidates);
                WriteStrings(writer, "skipped", usages.Skipped);
                writer.WriteEndObject();
            });
        }

        if (!usages.Found)
        {
            return $"'{usages.Name}' is not declared" + (usages.Candidates.Count > 0 ? $"; did you mean {string.Join(" or ", usages.Candidates.Select(candidate => $"'{candidate}'"))}?" : string.Empty);
        }

        StringBuilder builder = new();
        foreach (UsageInfo usage in usages.Usages)
        {
            builder.Append(format == OutputFormat.Compact ? $"{usage.File}:{usage.Line}:{usage.Column} {Kind(usage.Kind)} | {Delimit(usage.Text)}\n" : $"{usage.File}:{usage.Line}:{usage.Column}: {Kind(usage.Kind)}: {Delimit(usage.Text)}\n");
        }

        foreach (UsageInfo usage in usages.Uncertain)
        {
            builder.Append($"{usage.File}:{usage.Line}:{usage.Column} possible | {Delimit(usage.Text)}\n");
        }

        foreach (string file in usages.Skipped)
        {
            builder.Append($"{file} skipped: syntax errors\n");
        }

        return builder.ToString().TrimEnd('\n');
    }

    /// <inheritdoc />
    public string Render(ShowResult shown, OutputFormat format)
    {
        if (format == OutputFormat.Json)
        {
            return Json(writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("name", shown.Name);
                writer.WriteBoolean("found", shown.Found);
                writer.WriteString("file", shown.File);
                WriteString(writer, "kind", shown.Kind);
                writer.WriteNumber("startLine", shown.StartLine);
                writer.WriteNumber("endLine", shown.EndLine);
                writer.WriteString("text", shown.Text);
                writer.WriteBoolean("untrusted", true);
                WriteUsageList(writer, "usages", shown.Usages);
                WriteStrings(writer, "candidates", shown.Candidates);
                writer.WriteEndObject();
            });
        }

        if (!shown.Found)
        {
            return $"'{shown.Name}' is not declared in {Path.GetFileName(shown.File)}" + (shown.Candidates.Count > 0 ? $"; did you mean {string.Join(" or ", shown.Candidates.Select(candidate => $"'{candidate}'"))}?" : string.Empty);
        }

        StringBuilder builder = new();
        if (format == OutputFormat.Human)
        {
            builder.Append($"{shown.File}:{shown.StartLine}-{shown.EndLine} {shown.Kind} {shown.Name}\n{untrustedOpen}\n{shown.Text}\n{untrustedClose}");
        }
        else
        {
            builder.Append($"{untrustedOpen}\n{shown.Text}\n{untrustedClose}");
        }

        if (shown.Usages.Count > 0)
        {
            builder.Append("\n\n");
            builder.Append(string.Join('\n', shown.Usages.Select(usage => format == OutputFormat.Compact ? $"{usage.File}:{usage.Line} | {Delimit(usage.Text)}" : $"{usage.File}:{usage.Line}:{usage.Column}: {Kind(usage.Kind)}: {Delimit(usage.Text)}")));
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public string Render(RenameResult rename, OutputFormat format)
    {
        if (format == OutputFormat.Json)
        {
            return Json(writer =>
            {
                writer.WriteStartObject();
                writer.WriteBoolean("success", rename.Success);
                WriteString(writer, "problem", rename.Problem);
                writer.WriteBoolean("dryRun", rename.DryRun);
                writer.WriteNumber("occurrences", rename.Occurrences);
                writer.WritePropertyName("files");
                writer.WriteStartArray();
                foreach ((string file, string text) in rename.Files)
                {
                    writer.WriteStartObject();
                    writer.WriteString("file", file);
                    writer.WriteString("diff", edits.Diff(file, rename.Originals[file], text));
                    writer.WritePropertyName("edits");
                    writer.WriteStartArray();
                    foreach (TextEdit edit in rename.Edits.GetValueOrDefault(file) ?? [])
                    {
                        writer.WriteStartObject();
                        writer.WriteNumber("line", edit.Span.Line);
                        writer.WriteNumber("column", edit.Span.Column);
                        writer.WriteNumber("endLine", edit.Span.EndLine);
                        writer.WriteNumber("endColumn", edit.Span.EndColumn);
                        writer.WriteString("oldText", rename.Originals[file][edit.Span.Start.Offset..edit.Span.End.Offset]);
                        writer.WriteString("newText", edit.NewText);
                        writer.WriteEndObject();
                    }

                    writer.WriteEndArray();
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                WriteUsageList(writer, "uncertain", rename.Uncertain);
                WriteStrings(writer, "candidates", rename.Candidates);
                WriteStrings(writer, "skipped", rename.Skipped);
                writer.WritePropertyName("diagnostics");
                writer.WriteStartArray();
                foreach (Diagnostic diagnostic in rename.Diagnostics)
                {
                    writer.WriteStartObject();
                    writer.WriteString("code", diagnostic.Code);
                    writer.WriteString("message", diagnostic.Message);
                    writer.WriteString("file", diagnostic.Span.File);
                    writer.WriteNumber("line", diagnostic.Span.Line);
                    writer.WriteNumber("column", diagnostic.Span.Column);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            });
        }

        StringBuilder builder = new();
        if (!rename.Success)
        {
            builder.Append(rename.Problem);
            if (rename.Candidates.Count > 0)
            {
                builder.Append($"; did you mean {string.Join(" or ", rename.Candidates.Select(candidate => $"'{candidate}'"))}?");
            }

            foreach (Diagnostic diagnostic in rename.Diagnostics)
            {
                builder.Append($"\n{diagnostic.Span}: {diagnostic.Code}: {diagnostic.Message}");
            }

            return builder.ToString();
        }

        if (format == OutputFormat.Human || rename.DryRun)
        {
            foreach ((string file, string text) in rename.Files)
            {
                builder.Append(edits.Diff(file, rename.Originals[file], text));
            }
        }

        builder.Append($"{(rename.DryRun ? "would rename" : "renamed")} {rename.Occurrences} place{(rename.Occurrences == 1 ? string.Empty : "s")} in {rename.Files.Count} file{(rename.Files.Count == 1 ? string.Empty : "s")}");
        if (format == OutputFormat.Compact)
        {
            builder.Append(": ").Append(string.Join(", ", rename.Files.Keys));
        }

        foreach (UsageInfo usage in rename.Uncertain)
        {
            builder.Append($"\nnot changed, owner unknown: {usage.File}:{usage.Line}:{usage.Column}");
        }

        foreach (string file in rename.Skipped)
        {
            builder.Append($"\nskipped, syntax errors: {file}");
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public string Render(EditResult edit, OutputFormat format)
    {
        if (format == OutputFormat.Json)
        {
            return Json(writer =>
            {
                writer.WriteStartObject();
                writer.WriteBoolean("success", edit.Success);
                WriteString(writer, "problem", edit.Problem);
                writer.WriteBoolean("forced", edit.Forced);
                writer.WriteString("diff", edit.Diff);
                WriteStrings(writer, "candidates", edit.Candidates);
                writer.WritePropertyName("diagnostics");
                writer.WriteStartArray();
                foreach (Diagnostic diagnostic in edit.Introduced)
                {
                    writer.WriteStartObject();
                    writer.WriteString("code", diagnostic.Code);
                    writer.WriteString("message", diagnostic.Message);
                    writer.WriteNumber("line", diagnostic.Span.Line);
                    writer.WriteNumber("column", diagnostic.Span.Column);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            });
        }

        StringBuilder builder = new();
        if (!edit.Success)
        {
            builder.Append(edit.Problem);
            if (edit.Candidates.Count > 0)
            {
                builder.Append($"; did you mean {string.Join(" or ", edit.Candidates.Select(candidate => $"'{candidate}'"))}?");
            }
        }
        else
        {
            builder.Append(format == OutputFormat.Human ? edit.Diff : string.Empty);
            builder.Append(edit.Diff.Length == 0 ? "no change" : "edited");
            if (edit.Forced)
            {
                builder.Append(" (forced)");
            }
        }

        foreach (Diagnostic diagnostic in edit.Introduced)
        {
            builder.Append($"\n{diagnostic.Span.Line}:{diagnostic.Span.Column} {diagnostic.Code} {diagnostic.Message}");
        }

        return builder.ToString();
    }

    private string Kind(ReferenceKind kind)
        => kind.ToString().ToLowerInvariant();

    private string Delimit(string text)
        => $"{untrustedOpen}{text}{untrustedClose}";

    private string Json(Action<Utf8JsonWriter> write)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            write(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private void WriteString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    private void WriteStrings(Utf8JsonWriter writer, string name, IEnumerable<string> values)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        foreach (string value in values)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
    }

    private void WriteUsageList(Utf8JsonWriter writer, string name, IEnumerable<UsageInfo> usages)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        foreach (UsageInfo usage in usages)
        {
            writer.WriteStartObject();
            writer.WriteString("file", usage.File);
            writer.WriteNumber("line", usage.Line);
            writer.WriteNumber("column", usage.Column);
            writer.WriteString("kind", Kind(usage.Kind));
            writer.WriteString("text", usage.Text);
            writer.WriteBoolean("untrusted", true);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private void WriteEntry(Utf8JsonWriter writer, OutlineEntry entry)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", entry.Kind);
        writer.WriteString("name", entry.Name);
        writer.WriteString("path", entry.Path);
        WriteStrings(writer, "parameters", entry.Parameters);
        if (entry.Target is not null)
        {
            writer.WriteString("for", entry.Target);
        }

        if (entry.Extends.Count > 0)
        {
            WriteStrings(writer, "extends", entry.Extends);
        }

        if (entry.Slots.Count > 0)
        {
            WriteStrings(writer, "slots", entry.Slots);
        }
        WriteStrings(writer, "fields", entry.Fields);
        WriteString(writer, "type", entry.Type);
        if (entry.Documentation is null)
        {
            writer.WriteNull("doc");
        }
        else
        {
            writer.WritePropertyName("doc");
            writer.WriteStartObject();
            writer.WriteString("text", entry.Documentation);
            writer.WriteBoolean("untrusted", true);
            writer.WriteEndObject();
        }

        WriteStrings(writer, "modifiers", entry.Modifiers);
        writer.WriteNumber("startLine", entry.StartLine);
        writer.WriteNumber("endLine", entry.EndLine);
        writer.WritePropertyName("nodes");
        writer.WriteStartArray();
        foreach (OutlineEntry node in entry.Nodes)
        {
            WriteEntry(writer, node);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private void WriteOutline(Utf8JsonWriter writer, OutlineResult outline)
    {
        writer.WriteStartObject();
        writer.WriteString("file", outline.File);
        writer.WritePropertyName("imports");
        writer.WriteStartArray();
        foreach (OutlineImport import in outline.Imports)
        {
            writer.WriteStartObject();
            writer.WriteString("path", import.Path);
            WriteString(writer, "alias", import.Alias);
            WriteStrings(writer, "names", import.Names);
            if (import.IsStyleRequest)
            {
                writer.WriteBoolean("styles", true);
            }
            writer.WriteNumber("line", import.Line);
            writer.WriteBoolean("resolved", import.Resolved);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WritePropertyName("entities");
        writer.WriteStartArray();
        foreach (OutlineEntry entry in outline.Entries)
        {
            WriteEntry(writer, entry);
        }

        writer.WriteEndArray();
        writer.WritePropertyName("diagnostics");
        writer.WriteStartArray();
        foreach (Diagnostic diagnostic in outline.Diagnostics)
        {
            writer.WriteStartObject();
            writer.WriteString("code", diagnostic.Code);
            writer.WriteString("message", diagnostic.Message);
            writer.WriteNumber("line", diagnostic.Span.Line);
            writer.WriteNumber("column", diagnostic.Span.Column);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private string Signature(OutlineEntry entry)
    {
        StringBuilder builder = new();
        builder.Append(entry.Kind).Append(' ').Append(entry.Name);
        if (entry.Kind is "function" or "window" or "component" or "handler" && (entry.Parameters.Count > 0 || entry.Kind == "function"))
        {
            builder.Append('(').Append(string.Join(", ", entry.Parameters)).Append(')');
        }

        if (entry.Target is not null)
        {
            builder.Append(" for ").Append(entry.Target);
        }

        if (entry.Extends.Count > 0)
        {
            builder.Append(" extends ").Append(string.Join(", ", entry.Extends));
        }

        if (entry.Type is not null)
        {
            builder.Append(entry.Kind == "function" ? " -> " : ": ").Append(entry.Type);
        }

        foreach (string modifier in entry.Modifiers)
        {
            builder.Append(' ').Append(modifier);
        }

        return builder.ToString();
    }

    private string CompactOutline(OutlineResult outline)
    {
        if (outline.Diagnostics.Count > 0)
        {
            return string.Join('\n', outline.Diagnostics.Select(diagnostic => $"{diagnostic.Span.File}:{diagnostic.Span.Line}:{diagnostic.Span.Column} {diagnostic.Code} {diagnostic.Message}"));
        }

        StringBuilder builder = new();
        foreach (OutlineImport import in outline.Imports)
        {
            string found = import.Resolved ? string.Empty : " (not found)";
            builder.Append(import.IsStyleRequest
                ? $"import styles from \"{import.Path}\"{found}\n"
                : $"import \"{import.Path}\"{(import.Alias is null ? string.Empty : " as " + import.Alias)}{found}: {string.Join(' ', import.Names)}\n");
        }

        foreach (OutlineEntry entry in outline.Entries)
        {
            builder.Append(Signature(entry)).Append(' ').Append(entry.StartLine).Append('-').Append(entry.EndLine);
            if (entry.Fields.Count > 0)
            {
                builder.Append(" | ").Append(string.Join(", ", entry.Fields));
            }

            if (entry.Slots.Count > 0)
            {
                builder.Append(" | ").Append(string.Join(", ", entry.Slots));
            }

            if (entry.Documentation is not null)
            {
                builder.Append(" | doc: ").Append(untrustedOpen).Append(entry.Documentation.Replace("\n", " ", StringComparison.Ordinal)).Append(untrustedClose);
            }

            builder.Append('\n');
            foreach (OutlineEntry node in entry.Nodes)
            {
                builder.Append($"  {node.Name} {node.Kind} {node.StartLine}-{node.EndLine}\n");
            }
        }

        return builder.ToString().TrimEnd('\n');
    }

    private string HumanOutline(OutlineResult outline)
    {
        if (outline.Diagnostics.Count > 0)
        {
            return string.Join('\n', outline.Diagnostics.Select(diagnostic => $"{diagnostic.Span.File}:{diagnostic.Span.Line}:{diagnostic.Span.Column}: error {diagnostic.Code}: {diagnostic.Message}"));
        }

        StringBuilder builder = new();
        builder.Append(outline.File).Append('\n');
        if (outline.Imports.Count > 0)
        {
            builder.Append("imports:\n");
            foreach (OutlineImport import in outline.Imports)
            {
                string found = import.Resolved ? string.Empty : " (not found)";
                builder.Append(import.IsStyleRequest
                    ? $"  \"{import.Path}\"{found} requests its styles\n"
                    : $"  \"{import.Path}\"{(import.Alias is null ? string.Empty : " as " + import.Alias)}{found} brings {string.Join(", ", import.Names)}\n");
            }
        }

        foreach (OutlineEntry entry in outline.Entries)
        {
            builder.Append(Signature(entry)).Append("  (lines ").Append(entry.StartLine).Append('-').Append(entry.EndLine).Append(")\n");
            if (entry.Documentation is not null)
            {
                builder.Append("  doc: ").Append(untrustedOpen).Append(entry.Documentation).Append(untrustedClose).Append('\n');
            }

            foreach (string slot in entry.Slots)
            {
                builder.Append("  ").Append(slot).Append('\n');
            }

            foreach (string field in entry.Fields)
            {
                builder.Append("  ").Append(field).Append('\n');
            }

            foreach (OutlineEntry node in entry.Nodes)
            {
                builder.Append($"  {node.Path}  {node.Kind}  (lines {node.StartLine}-{node.EndLine})\n");
            }
        }

        return builder.ToString().TrimEnd('\n');
    }
}
