namespace Markwardt.ControlScript;

/// <summary>
/// The text of a source file together with its path, able to turn offsets into line and column locations.
/// </summary>
/// <param name="path">The path used in locations and diagnostics.</param>
/// <param name="text">The full text, including a leading byte order mark if any.</param>
internal sealed class SourceText(string path, string text)
{
    private List<int>? lineStartCache;

    /// <summary>
    /// Gets the path used in locations and diagnostics.
    /// </summary>
    public string Path { get; } = path;

    /// <summary>
    /// Gets the full text.
    /// </summary>
    public string Text { get; } = text;

    /// <summary>
    /// Gets the number of lines, counting a final line without a newline.
    /// </summary>
    public int LineCount => LineStarts.Count;

    private List<int> LineStarts => lineStartCache ??= FindLineStarts();

    /// <summary>
    /// Gets the location of an offset.
    /// </summary>
    /// <param name="offset">The 0-based UTF-16 offset, from 0 to the text length.</param>
    /// <returns>The location, with the column counted in Unicode scalar values.</returns>
    public SourceLocation GetLocation(int offset)
    {
        int clamped = Math.Clamp(offset, 0, Text.Length);
        int index = LineStarts.BinarySearch(clamped);
        int line = index >= 0 ? index : ~index - 1;
        int column = 1;

        for (int position = LineStarts[line]; position < clamped; position++)
        {
            if (!char.IsLowSurrogate(Text[position]))
            {
                column++;
            }
        }

        return new() { Line = line + 1, Column = column, Offset = clamped };
    }

    /// <summary>
    /// Gets the range between two offsets.
    /// </summary>
    /// <param name="start">The offset of the first character.</param>
    /// <param name="end">The offset after the last character.</param>
    /// <returns>The range.</returns>
    public SourceSpan GetSpan(int start, int end)
        => new() { File = Path, Start = GetLocation(start), End = GetLocation(end) };

    /// <summary>
    /// Gets the text of a line without its line ending.
    /// </summary>
    /// <param name="line">The 1-based line.</param>
    /// <returns>The line text, or an empty string when the line does not exist.</returns>
    public string GetLineText(int line)
    {
        if (line < 1 || line > LineStarts.Count)
        {
            return "";
        }

        int start = LineStarts[line - 1];
        int end = line < LineStarts.Count ? LineStarts[line] : Text.Length;
        return Text[start..end].TrimEnd('\r', '\n');
    }

    private List<int> FindLineStarts()
    {
        List<int> starts = [0];

        for (int index = 0; index < Text.Length; index++)
        {
            if (Text[index] == '\n')
            {
                starts.Add(index + 1);
            }
        }

        return starts;
    }
}
