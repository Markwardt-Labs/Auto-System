namespace Markwardt.ControlScript;

/// <summary>
/// Reads and writes Csv text (RFC 4180 quoting).
/// </summary>
internal interface ICsvFormat
{
    /// <summary>
    /// Parses Csv: with a header into a list of maps keyed by the header cells (every value a string), without one into a list of lists.
    /// </summary>
    /// <param name="text">The Csv text.</param>
    /// <param name="delimiter">The one-character delimiter.</param>
    /// <param name="hasHeader">Whether the first row names the columns.</param>
    /// <returns>The rows.</returns>
    /// <exception cref="ScriptException">A <c>ParseError</c> for an unterminated quote and a <c>ValueError</c> for a bad delimiter.</exception>
    ScriptValue Parse(string text, string delimiter = ",", bool hasHeader = true);

    /// <summary>
    /// Writes rows given as maps (a header from the first row's keys or <paramref name="columns"/>) or as lists (no header). Lines end with <c>\n</c>.
    /// </summary>
    /// <param name="rows">The list of rows.</param>
    /// <param name="delimiter">The one-character delimiter.</param>
    /// <param name="columns">The column names for map rows, or <see langword="null" /> to take them from the first row.</param>
    /// <returns>The Csv text.</returns>
    string Serialize(ScriptValue rows, string delimiter = ",", IReadOnlyList<string>? columns = null);
}

/// <summary>
/// The Csv implementation.
/// </summary>
internal sealed class CsvFormat : ICsvFormat
{
    private string Cell(ScriptValue value)
        => value is NullValue ? string.Empty : value.ToText();

    private char Delimiter(string delimiter)
        => delimiter.Length == 1 && delimiter[0] is not ('"' or '\n' or '\r') ? delimiter[0] : throw ScriptException.ValueError("The delimiter must be one character other than a quote or a line break");

    private void Line(StringBuilder builder, IEnumerable<string> cells, char separator)
    {
        bool first = true;
        foreach (string cell in cells)
        {
            if (!first)
            {
                builder.Append(separator);
            }

            first = false;
            bool quote = cell.Contains(separator) || cell.Contains('"') || cell.Contains('\n') || cell.Contains('\r') || (cell.Length > 0 && (cell[0] == ' ' || cell[^1] == ' '));
            builder.Append(quote ? "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : cell);
        }

        builder.Append('\n');
    }

    /// <inheritdoc />
    public ScriptValue Parse(string text, string delimiter = ",", bool hasHeader = true)
    {
        char separator = Delimiter(delimiter);
        List<List<string>> rows = Read(text.TrimStart('﻿'), separator);
        if (!hasHeader)
        {
            return ListValue.Of(rows.Select(row => (ScriptValue)ListValue.Of(row.Select(cell => (ScriptValue)new StringValue(cell)))));
        }

        if (rows.Count == 0)
        {
            return new ListValue();
        }

        List<string> header = rows[0];
        return ListValue.Of(rows.Skip(1).Select(row =>
        {
            MapValue map = new();
            for (int index = 0; index < Math.Max(header.Count, row.Count); index++)
            {
                string key = index < header.Count ? header[index] : $"column{index + 1}";
                map.Entries[key] = new StringValue(index < row.Count ? row[index] : string.Empty);
            }

            return (ScriptValue)map;
        }));
    }

    /// <inheritdoc />
    public string Serialize(ScriptValue rows, string delimiter = ",", IReadOnlyList<string>? columns = null)
    {
        char separator = Delimiter(delimiter);
        ListValue list = rows as ListValue ?? throw ScriptException.TypeError($"Csv rows must be a List but the value is {rows.TypeName}");
        StringBuilder builder = new();
        List<string>? header = columns?.ToList();
        if (header is null && list.Count > 0 && list[0] is MapValue first)
        {
            header = [.. first.Entries.Keys];
        }

        if (header is not null && (columns is not null || list.Count > 0))
        {
            Line(builder, header, separator);
        }

        foreach (ScriptValue row in list.Items)
        {
            switch (row)
            {
                case MapValue map:
                    Line(builder, (header ?? [.. map.Entries.Keys]).Select(column => map.Entries.TryGetValue(column, out ScriptValue? cell) ? Cell(cell) : string.Empty), separator);
                    break;
                case ListValue cells:
                    Line(builder, cells.Items.Select(Cell), separator);
                    break;
                default:
                    throw ScriptException.TypeError($"A Csv row must be a Map or a List but is {row.TypeName}");
            }
        }

        return builder.ToString();
    }

    private List<List<string>> Read(string text, char separator)
    {
        List<List<string>> rows = [];
        List<string> row = [];
        StringBuilder cell = new();
        bool quoted = false;
        bool wasQuoted = false;
        int line = 1;
        int lineStart = 0;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (quoted)
            {
                if (character == '"')
                {
                    if (index + 1 < text.Length && text[index + 1] == '"')
                    {
                        cell.Append('"');
                        index++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    if (character == '\n')
                    {
                        line++;
                        lineStart = index + 1;
                    }

                    cell.Append(character);
                }

                continue;
            }

            if (character == '"' && cell.Length == 0 && !wasQuoted)
            {
                quoted = true;
                wasQuoted = true;
            }
            else if (character == separator)
            {
                row.Add(cell.ToString());
                cell.Clear();
                wasQuoted = false;
            }
            else if (character is '\n' or '\r')
            {
                if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                if (row.Count > 0 || cell.Length > 0 || wasQuoted)
                {
                    row.Add(cell.ToString());
                    rows.Add(row);
                }

                cell.Clear();
                wasQuoted = false;
                row = [];
                line++;
                lineStart = index + 1;
            }
            else
            {
                cell.Append(character);
            }
        }

        if (quoted)
        {
            throw ScriptException.ParseError($"A quoted Csv field is not closed (line {line}, column {text.Length - lineStart + 1})", MapValue.Of([new("line", line), new("column", text.Length - lineStart + 1)]));
        }

        if (cell.Length > 0 || row.Count > 0 || wasQuoted)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
