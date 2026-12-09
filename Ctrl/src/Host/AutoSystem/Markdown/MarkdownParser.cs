namespace Markwardt.ControlScript;

/// <summary>
/// Reads the Markdown that agents write (headings, paragraphs, emphasis, code, lists, quotes, tables, links) into a tree of plain maps and lists.
/// </summary>
internal interface IMarkdownParser
{
    /// <summary>
    /// Parses a document.
    /// </summary>
    /// <param name="text">The Markdown.</param>
    /// <returns>The blocks: Maps with a <c>kind</c> of <c>heading</c>, <c>paragraph</c>, <c>code</c>, <c>quote</c>, <c>list</c>, <c>table</c> or <c>rule</c>, whose inline content is lists of Maps with a <c>kind</c> of <c>text</c>, <c>strong</c>, <c>emphasis</c>, <c>strike</c>, <c>code</c>, <c>link</c>, <c>image</c> or <c>break</c>.</returns>
    JsonArray Parse(string text);
}

/// <inheritdoc />
internal sealed class MarkdownParser : IMarkdownParser
{
    private readonly Regex heading = new(@"^ {0,3}(#{1,6})(?:[ \t]+(.*?))?(?:[ \t]+#+)?[ \t]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly Regex rule = new(@"^ {0,3}([-*_])(?:[ \t]*\1){2,}[ \t]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly Regex fence = new(@"^ {0,3}(`{3,}|~{3,})[ \t]*([^`\s]*)[^`]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly Regex marker = new(@"^( {0,3})([-*+]|\d{1,9}[.)])([ \t]+|$)(.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly Regex delimiter = new(@"^[ \t]*\|?[ \t]*:?-+:?[ \t]*(\|[ \t]*:?-+:?[ \t]*)*\|?[ \t]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly Regex address = new(@"^https?://[^\s<>\[\]()]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly string punctuation = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    private JsonObject Block(string kind)
        => new() { ["kind"] = kind };

    private JsonObject Inline(string kind, string? text = null)
    {
        JsonObject node = new() { ["kind"] = kind };
        if (text is not null)
        {
            node["text"] = text;
        }

        return node;
    }

    private bool IsBlank(string line)
        => line.AsSpan().Trim().Length == 0;

    private bool StartsBlock(string line, bool interruptsList)
    {
        if (heading.IsMatch(line) || rule.IsMatch(line) || fence.IsMatch(line) || line.TrimStart().StartsWith('>'))
        {
            return true;
        }

        Match match = marker.Match(line);
        return match.Success && match.Groups[4].Value.Length > 0 && (interruptsList || !char.IsDigit(match.Groups[2].Value[0]) || match.Groups[2].Value.StartsWith('1'));
    }

    private bool StartsTable(IReadOnlyList<string> lines, int index)
        => index + 1 < lines.Count && lines[index].Contains('|', StringComparison.Ordinal) && delimiter.IsMatch(lines[index + 1]) && lines[index + 1].Contains('-', StringComparison.Ordinal) && SplitRow(lines[index]).Count == SplitRow(lines[index + 1]).Count;

    private List<string> SplitRow(string line)
    {
        string trimmed = line.Trim();
        if (trimmed.StartsWith('|'))
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.EndsWith('|') && !trimmed.EndsWith("\\|", StringComparison.Ordinal))
        {
            trimmed = trimmed[..^1];
        }

        List<string> cells = [];
        StringBuilder cell = new();
        for (int index = 0; index < trimmed.Length; index++)
        {
            if (trimmed[index] == '\\' && index + 1 < trimmed.Length && trimmed[index + 1] == '|')
            {
                cell.Append('|');
                index++;
            }
            else if (trimmed[index] == '|')
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
            }
            else
            {
                cell.Append(trimmed[index]);
            }
        }

        cells.Add(cell.ToString().Trim());
        return cells;
    }

    private string Strip(string line, int width)
    {
        int removed = 0;
        int index = 0;
        while (index < line.Length && removed < width && line[index] is ' ' or '\t')
        {
            removed += line[index] == '\t' ? 4 : 1;
            index++;
        }

        return line[index..];
    }

    private int Indentation(string line)
    {
        int width = 0;
        foreach (char character in line)
        {
            if (character == ' ')
            {
                width++;
            }
            else if (character == '\t')
            {
                width += 4;
            }
            else
            {
                break;
            }
        }

        return width;
    }

    private JsonArray Blocks(IReadOnlyList<string> lines)
    {
        JsonArray blocks = [];
        int index = 0;
        while (index < lines.Count)
        {
            string line = lines[index];
            if (IsBlank(line))
            {
                index++;
                continue;
            }

            Match fenced = fence.Match(line);
            if (fenced.Success)
            {
                index = Code(lines, index, fenced, blocks);
                continue;
            }

            Match titled = heading.Match(line);
            if (titled.Success)
            {
                JsonObject block = Block("heading");
                block["level"] = titled.Groups[1].Length;
                block["inlines"] = Inlines(titled.Groups[2].Value.Trim());
                blocks.Add(block);
                index++;
                continue;
            }

            if (rule.IsMatch(line))
            {
                blocks.Add(Block("rule"));
                index++;
                continue;
            }

            if (line.TrimStart().StartsWith('>'))
            {
                index = Quote(lines, index, blocks);
                continue;
            }

            if (marker.IsMatch(line))
            {
                index = List(lines, index, blocks);
                continue;
            }

            if (StartsTable(lines, index))
            {
                index = Table(lines, index, blocks);
                continue;
            }

            index = Paragraph(lines, index, blocks);
        }

        return blocks;
    }

    private int Code(IReadOnlyList<string> lines, int start, Match opening, JsonArray blocks)
    {
        string fenceText = opening.Groups[1].Value;
        List<string> body = [];
        int index = start + 1;
        int indentation = Indentation(lines[start]);
        while (index < lines.Count)
        {
            string trimmed = lines[index].Trim();
            if (trimmed.Length >= fenceText.Length && trimmed.All(character => character == fenceText[0]))
            {
                index++;
                break;
            }

            body.Add(Strip(lines[index], indentation));
            index++;
        }

        JsonObject block = Block("code");
        block["language"] = opening.Groups[2].Value;
        block["text"] = string.Join('\n', body);
        blocks.Add(block);
        return index;
    }

    private int Quote(IReadOnlyList<string> lines, int start, JsonArray blocks)
    {
        List<string> inner = [];
        int index = start;
        while (index < lines.Count)
        {
            string trimmed = lines[index].TrimStart();
            if (trimmed.StartsWith('>'))
            {
                string rest = trimmed[1..];
                inner.Add(rest.StartsWith(' ') ? rest[1..] : rest);
            }
            else if (!IsBlank(lines[index]) && inner.Count > 0 && !IsBlank(inner[^1]) && !StartsBlock(lines[index], false))
            {
                inner.Add(lines[index]);
            }
            else
            {
                break;
            }

            index++;
        }

        JsonObject block = Block("quote");
        block["blocks"] = Blocks(inner);
        blocks.Add(block);
        return index;
    }

    private int List(IReadOnlyList<string> lines, int start, JsonArray blocks)
    {
        Match first = marker.Match(lines[start]);
        bool ordered = char.IsDigit(first.Groups[2].Value[0]);
        char closing = ordered ? first.Groups[2].Value[^1] : first.Groups[2].Value[0];
        JsonArray items = [];
        int index = start;
        while (index < lines.Count)
        {
            Match item = marker.Match(lines[index]);
            bool sameKind = item.Success && char.IsDigit(item.Groups[2].Value[0]) == ordered && (ordered ? item.Groups[2].Value[^1] : item.Groups[2].Value[0]) == closing && Indentation(lines[index]) < 4;
            if (!sameKind)
            {
                break;
            }

            int content = item.Groups[1].Length + item.Groups[2].Length + Math.Min(Math.Max(item.Groups[3].Length, 1), 4);
            List<string> inner = [item.Groups[4].Value];
            index++;
            while (index < lines.Count)
            {
                string line = lines[index];
                if (IsBlank(line))
                {
                    int ahead = index + 1;
                    while (ahead < lines.Count && IsBlank(lines[ahead]))
                    {
                        ahead++;
                    }

                    if (ahead < lines.Count && Indentation(lines[ahead]) >= content)
                    {
                        inner.Add(string.Empty);
                        index++;
                        continue;
                    }

                    break;
                }

                if (Indentation(line) >= content)
                {
                    inner.Add(Strip(line, content));
                    index++;
                }
                else if (!IsBlank(inner[^1]) && !StartsBlock(line, true) && !marker.IsMatch(line))
                {
                    inner.Add(line.TrimStart());
                    index++;
                }
                else
                {
                    break;
                }
            }

            items.Add(Blocks(inner));
            while (index < lines.Count && IsBlank(lines[index]) && index + 1 < lines.Count && marker.IsMatch(lines[index + 1]))
            {
                index++;
            }
        }

        JsonObject block = Block("list");
        block["ordered"] = ordered;
        block["start"] = ordered ? int.Parse(first.Groups[2].Value[..^1], CultureInfo.InvariantCulture) : 1;
        block["items"] = items;
        blocks.Add(block);
        return index;
    }

    private int Table(IReadOnlyList<string> lines, int start, JsonArray blocks)
    {
        List<string> header = SplitRow(lines[start]);
        JsonArray alignments = [.. SplitRow(lines[start + 1]).Select(cell => (JsonNode?)(cell.StartsWith(':') && cell.EndsWith(':') ? "center" : cell.EndsWith(':') ? "right" : cell.StartsWith(':') ? "left" : null))];
        JsonArray rows = [];
        int index = start + 2;
        while (index < lines.Count && !IsBlank(lines[index]) && !StartsBlock(lines[index], true))
        {
            List<string> cells = SplitRow(lines[index]);
            rows.Add(new JsonArray([.. Enumerable.Range(0, header.Count).Select(column => (JsonNode?)Inlines(column < cells.Count ? cells[column] : string.Empty))]));
            index++;
        }

        JsonObject block = Block("table");
        block["header"] = new JsonArray([.. header.Select(cell => (JsonNode?)Inlines(cell))]);
        block["alignments"] = alignments;
        block["rows"] = rows;
        blocks.Add(block);
        return index;
    }

    private int Paragraph(IReadOnlyList<string> lines, int start, JsonArray blocks)
    {
        List<string> body = [lines[start].TrimStart()];
        int index = start + 1;
        while (index < lines.Count && !IsBlank(lines[index]) && !StartsBlock(lines[index], false) && !StartsTable(lines, index))
        {
            body.Add(lines[index].TrimStart());
            index++;
        }

        JsonObject block = Block("paragraph");
        block["inlines"] = Inlines(string.Join('\n', body).TrimEnd());
        blocks.Add(block);
        return index;
    }

    private JsonArray Inlines(string text)
        => [.. InlineNodes(text)];

    private List<JsonObject> InlineNodes(string text)
    {
        List<JsonObject> nodes = [];
        StringBuilder plain = new();
        void Flush()
        {
            if (plain.Length > 0)
            {
                nodes.Add(Inline("text", plain.ToString()));
                plain.Clear();
            }
        }

        int index = 0;
        while (index < text.Length)
        {
            char character = text[index];
            if (character == '\\' && index + 1 < text.Length && punctuation.Contains(text[index + 1], StringComparison.Ordinal))
            {
                plain.Append(text[index + 1]);
                index += 2;
            }
            else if (character == '\\' && index + 1 < text.Length && text[index + 1] == '\n')
            {
                Flush();
                nodes.Add(Inline("break"));
                index += 2;
            }
            else if (character == '\n')
            {
                bool hard = plain.Length >= 2 && plain[^1] == ' ' && plain[^2] == ' ';
                while (plain.Length > 0 && plain[^1] == ' ')
                {
                    plain.Length--;
                }

                if (hard)
                {
                    Flush();
                    nodes.Add(Inline("break"));
                }
                else
                {
                    plain.Append(' ');
                }

                index++;
            }
            else if (character == '`')
            {
                int length = RunLength(text, index, '`');
                int close = FindRun(text, index + length, '`', length);
                if (close < 0)
                {
                    plain.Append('`', length);
                    index += length;
                    continue;
                }

                Flush();
                string code = text[(index + length)..close].Replace('\n', ' ');
                nodes.Add(Inline("code", code.Length > 2 && code.StartsWith(' ') && code.EndsWith(' ') && code.Trim().Length > 0 ? code[1..^1] : code));
                index = close + length;
            }
            else if (character is '[' or '!' && TryLink(text, index, out JsonObject? link, out int end))
            {
                Flush();
                nodes.Add(link!);
                index = end;
            }
            else if (character == '<' && TryAutolink(text, index, out JsonObject? auto, out int autoEnd))
            {
                Flush();
                nodes.Add(auto!);
                index = autoEnd;
            }
            else if (character == 'h' && (index == 0 || !char.IsLetterOrDigit(text[index - 1])) && address.Match(text[index..]) is { Success: true } bare)
            {
                string url = bare.Value.TrimEnd('.', ',', ';', ':', '!', '?', '\'', '"');
                Flush();
                nodes.Add(Link(url, [Inline("text", url)]));
                index += url.Length;
            }
            else if (character is '*' or '_' or '~' && TryEmphasis(text, index, out JsonObject? emphasis, out int emphasisEnd))
            {
                Flush();
                nodes.Add(emphasis!);
                index = emphasisEnd;
            }
            else
            {
                plain.Append(character);
                index++;
            }
        }

        Flush();
        return nodes;
    }

    private JsonObject Link(string url, IEnumerable<JsonObject> children)
    {
        JsonObject node = Inline("link");
        node["url"] = url;
        node["children"] = new JsonArray([.. children]);
        return node;
    }

    private int RunLength(string text, int index, char character)
    {
        int length = 0;
        while (index + length < text.Length && text[index + length] == character)
        {
            length++;
        }

        return length;
    }

    private int FindRun(string text, int from, char character, int length)
    {
        int index = from;
        while (index < text.Length)
        {
            if (text[index] == character)
            {
                int run = RunLength(text, index, character);
                if (run == length)
                {
                    return index;
                }

                index += run;
            }
            else
            {
                index++;
            }
        }

        return -1;
    }

    private int FindClosingBracket(string text, int open)
    {
        int depth = 0;
        for (int index = open; index < text.Length; index++)
        {
            if (text[index] == '\\')
            {
                index++;
            }
            else if (text[index] == '[')
            {
                depth++;
            }
            else if (text[index] == ']' && --depth == 0)
            {
                return index;
            }
        }

        return -1;
    }

    private bool TryLink(string text, int start, out JsonObject? node, out int end)
    {
        node = null;
        end = start;
        bool image = text[start] == '!';
        int open = image ? start + 1 : start;
        if (open >= text.Length || text[open] != '[')
        {
            return false;
        }

        int close = FindClosingBracket(text, open);
        if (close < 0 || close + 1 >= text.Length || text[close + 1] != '(')
        {
            return false;
        }

        int depth = 0;
        int stop = -1;
        for (int index = close + 1; index < text.Length; index++)
        {
            if (text[index] == '(')
            {
                depth++;
            }
            else if (text[index] == ')' && --depth == 0)
            {
                stop = index;
                break;
            }
        }

        if (stop < 0)
        {
            return false;
        }

        string target = text[(close + 2)..stop].Trim();
        int space = target.IndexOfAny([' ', '\t']);
        string url = (space < 0 ? target : target[..space]).Trim('<', '>');
        string label = text[(open + 1)..close];
        end = stop + 1;
        if (image)
        {
            node = Inline("image", label);
            node["url"] = url;
            return true;
        }

        node = Link(url, InlineNodes(label));
        return true;
    }

    private bool TryAutolink(string text, int start, out JsonObject? node, out int end)
    {
        node = null;
        end = start;
        int close = text.IndexOf('>', start);
        if (close < 0)
        {
            return false;
        }

        string url = text[(start + 1)..close];
        if (!address.IsMatch(url) || url.Contains(' ', StringComparison.Ordinal))
        {
            return false;
        }

        node = Link(url, [Inline("text", url)]);
        end = close + 1;
        return true;
    }

    private bool TryEmphasis(string text, int start, out JsonObject? node, out int end)
    {
        node = null;
        end = start;
        char character = text[start];
        int run = RunLength(text, start, character);
        int length = character == '~' ? (run >= 2 ? 2 : 0) : Math.Min(run, 2);
        if (length == 0 || start + length >= text.Length || char.IsWhiteSpace(text[start + length]))
        {
            return false;
        }

        if (character == '_' && start > 0 && char.IsLetterOrDigit(text[start - 1]))
        {
            return false;
        }

        int index = start + length;
        while (index < text.Length)
        {
            if (text[index] == '\\')
            {
                index += 2;
                continue;
            }

            if (text[index] == '`')
            {
                int skip = RunLength(text, index, '`');
                int close = FindRun(text, index + skip, '`', skip);
                index = close < 0 ? index + skip : close + skip;
                continue;
            }

            if (text[index] == character && !char.IsWhiteSpace(text[index - 1]))
            {
                int closing = RunLength(text, index, character);
                bool boundary = character != '_' || index + length >= text.Length || !char.IsLetterOrDigit(text[index + length]);
                if (closing >= length && boundary && index > start + length)
                {
                    node = Inline(character == '~' ? "strike" : length == 2 ? "strong" : "emphasis");
                    node["children"] = Inlines(text[(start + length)..index]);
                    end = index + length;
                    return true;
                }

                index += closing;
                continue;
            }

            index++;
        }

        return false;
    }

    /// <inheritdoc />
    public JsonArray Parse(string text)
        => Blocks(text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'));
}
