namespace Markwardt.ControlScript;

/// <summary>
/// Applies text edits to a source text atomically.
/// </summary>
internal interface ITextEdits
{
    /// <summary>
    /// Applies the edits, which all refer to the original text. Nothing is applied unless every edit is valid.
    /// </summary>
    /// <param name="text">The original text.</param>
    /// <param name="edits">The edits, in any order.</param>
    /// <returns>The edited text.</returns>
    /// <exception cref="TextEditException">An edit lies outside the text, or two edits overlap.</exception>
    string Apply(string text, IEnumerable<TextEdit> edits);

    /// <summary>
    /// Checks the edits without applying them.
    /// </summary>
    /// <param name="textLength">The length of the original text.</param>
    /// <param name="edits">The edits.</param>
    /// <returns>A description of the first problem, or null when the edits can be applied.</returns>
    string? Validate(int textLength, IEnumerable<TextEdit> edits);

    /// <summary>
    /// Removes edits that are identical to an earlier one, so several diagnostics that suggest the same fix do not count as an overlap.
    /// </summary>
    /// <param name="edits">The edits.</param>
    /// <returns>The distinct edits.</returns>
    IReadOnlyList<TextEdit> Distinct(IEnumerable<TextEdit> edits);

    /// <summary>
    /// Renders the difference between two texts as a unified diff with three lines of context.
    /// </summary>
    /// <param name="path">The file name shown in the header.</param>
    /// <param name="before">The original text.</param>
    /// <param name="after">The new text.</param>
    /// <returns>The diff, or an empty string when the texts are equal.</returns>
    string Diff(string path, string before, string after);
}

/// <inheritdoc />
internal sealed class TextEdits : ITextEdits
{
    /// <inheritdoc />
    public string Apply(string text, IEnumerable<TextEdit> edits)
    {
        List<TextEdit> ordered = [.. edits.OrderBy(edit => edit.Span.Start.Offset).ThenBy(edit => edit.Span.End.Offset)];
        if (Validate(text.Length, ordered) is { } problem)
        {
            throw new TextEditException(problem);
        }

        StringBuilder builder = new();
        int position = 0;
        foreach (TextEdit edit in ordered)
        {
            builder.Append(text, position, edit.Span.Start.Offset - position);
            builder.Append(edit.NewText);
            position = edit.Span.End.Offset;
        }

        builder.Append(text, position, text.Length - position);
        return builder.ToString();
    }

    /// <inheritdoc />
    public string? Validate(int textLength, IEnumerable<TextEdit> edits)
    {
        List<TextEdit> ordered = [.. edits.OrderBy(edit => edit.Span.Start.Offset).ThenBy(edit => edit.Span.End.Offset)];
        for (int index = 0; index < ordered.Count; index++)
        {
            TextEdit edit = ordered[index];
            if (edit.Span.Start.Offset < 0 || edit.Span.End.Offset > textLength || edit.Span.End.Offset < edit.Span.Start.Offset)
            {
                return $"the edit at {edit.Span} lies outside the text";
            }

            if (index == 0)
            {
                continue;
            }

            TextEdit previous = ordered[index - 1];
            if (edit.Span.Start.Offset < previous.Span.End.Offset)
            {
                return $"the edits at {previous.Span} and {edit.Span} overlap";
            }

            if (edit.Span.Start.Offset == previous.Span.Start.Offset && edit.Span.Start.Offset == edit.Span.End.Offset && previous.Span.Start.Offset == previous.Span.End.Offset)
            {
                return $"two insertions at {edit.Span} have no defined order";
            }
        }

        return null;
    }

    /// <inheritdoc />
    public IReadOnlyList<TextEdit> Distinct(IEnumerable<TextEdit> edits)
    {
        List<TextEdit> result = [];
        foreach (TextEdit edit in edits)
        {
            if (!result.Exists(existing => existing.Span.Start.Offset == edit.Span.Start.Offset && existing.Span.End.Offset == edit.Span.End.Offset && existing.NewText == edit.NewText))
            {
                result.Add(edit);
            }
        }

        return result;
    }

    /// <inheritdoc />
    public string Diff(string path, string before, string after)
    {
        if (before == after)
        {
            return string.Empty;
        }

        string[] left = before.Split('\n');
        string[] right = after.Split('\n');
        int[,] lengths = new int[left.Length + 1, right.Length + 1];
        for (int row = left.Length - 1; row >= 0; row--)
        {
            for (int column = right.Length - 1; column >= 0; column--)
            {
                lengths[row, column] = left[row] == right[column] ? lengths[row + 1, column + 1] + 1 : Math.Max(lengths[row + 1, column], lengths[row, column + 1]);
            }
        }

        List<(char Mark, string Line)> script = [];
        int leftIndex = 0;
        int rightIndex = 0;
        while (leftIndex < left.Length && rightIndex < right.Length)
        {
            if (left[leftIndex] == right[rightIndex])
            {
                script.Add((' ', left[leftIndex]));
                leftIndex++;
                rightIndex++;
            }
            else if (lengths[leftIndex + 1, rightIndex] >= lengths[leftIndex, rightIndex + 1])
            {
                script.Add(('-', left[leftIndex++]));
            }
            else
            {
                script.Add(('+', right[rightIndex++]));
            }
        }

        while (leftIndex < left.Length)
        {
            script.Add(('-', left[leftIndex++]));
        }

        while (rightIndex < right.Length)
        {
            script.Add(('+', right[rightIndex++]));
        }

        StringBuilder builder = new();
        builder.Append("--- ").Append(path).Append('\n').Append("+++ ").Append(path).Append('\n');
        bool[] show = new bool[script.Count];
        for (int index = 0; index < script.Count; index++)
        {
            if (script[index].Mark == ' ')
            {
                continue;
            }

            for (int near = Math.Max(0, index - 3); near <= Math.Min(script.Count - 1, index + 3); near++)
            {
                show[near] = true;
            }
        }

        int oldLine = 1;
        int newLine = 1;
        int cursor = 0;
        while (cursor < script.Count)
        {
            if (!show[cursor])
            {
                (oldLine, newLine) = Advance(script[cursor].Mark, oldLine, newLine);
                cursor++;
                continue;
            }

            int end = cursor;
            while (end < script.Count && show[end])
            {
                end++;
            }

            int oldCount = script.Skip(cursor).Take(end - cursor).Count(entry => entry.Mark != '+');
            int newCount = script.Skip(cursor).Take(end - cursor).Count(entry => entry.Mark != '-');
            builder.Append($"@@ -{oldLine},{oldCount} +{newLine},{newCount} @@\n");
            for (int index = cursor; index < end; index++)
            {
                builder.Append(script[index].Mark).Append(script[index].Line).Append('\n');
                (oldLine, newLine) = Advance(script[index].Mark, oldLine, newLine);
            }

            cursor = end;
        }

        return builder.ToString();
    }

    private (int Old, int New) Advance(char mark, int oldLine, int newLine)
        => mark switch
        {
            '-' => (oldLine + 1, newLine),
            '+' => (oldLine, newLine + 1),
            _ => (oldLine + 1, newLine + 1),
        };
}
