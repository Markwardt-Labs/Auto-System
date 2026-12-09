namespace Markwardt.ControlScript;

/// <summary>
/// Finds the comments of a source text in the gaps between its tokens.
/// </summary>
internal interface ICommentScanner
{
    /// <summary>
    /// Scans for comments.
    /// </summary>
    /// <param name="source">The source text.</param>
    /// <param name="tokens">The real tokens of the text in order.</param>
    /// <returns>The comments in order.</returns>
    IReadOnlyList<SourceComment> Scan(SourceText source, IReadOnlyList<SyntaxToken> tokens);
}

/// <inheritdoc />
internal sealed class CommentScanner : ICommentScanner
{
    /// <inheritdoc />
    public IReadOnlyList<SourceComment> Scan(SourceText source, IReadOnlyList<SyntaxToken> tokens)
    {
        List<SourceComment> comments = [];
        int position = 0;
        foreach (SyntaxToken token in tokens)
        {
            ScanGap(source, position, token.Span.Start.Offset, comments);
            position = token.Span.End.Offset;
        }

        ScanGap(source, position, source.Text.Length, comments);
        return comments;
    }

    private void ScanGap(SourceText source, int start, int end, List<SourceComment> comments)
    {
        string text = source.Text;
        int index = start;
        while (index < end)
        {
            char current = text[index];
            if (index == 0 && current == '#' && index + 1 < end && text[index + 1] == '!')
            {
                int lineEnd = LineEnd(text, index);
                comments.Add(Create(source, index, lineEnd, CommentKind.Shebang));
                index = lineEnd;
            }
            else if (current == '/' && index + 1 < end && text[index + 1] == '/')
            {
                int lineEnd = Math.Min(LineEnd(text, index), end);
                bool isDocumentation = lineEnd - index >= 3 && text[index + 2] == '/' && (lineEnd - index == 3 || text[index + 3] != '/');
                comments.Add(Create(source, index, lineEnd, isDocumentation ? CommentKind.Documentation : CommentKind.Line));
                index = lineEnd;
            }
            else if (current == '/' && index + 1 < end && text[index + 1] == '*')
            {
                int close = BlockEnd(text, index, end);
                comments.Add(Create(source, index, close, CommentKind.Block));
                index = close;
            }
            else
            {
                index++;
            }
        }
    }

    private int LineEnd(string text, int from)
    {
        int index = from;
        while (index < text.Length && text[index] != '\n' && text[index] != '\r')
        {
            index++;
        }

        return index;
    }

    private int BlockEnd(string text, int from, int limit)
    {
        int depth = 0;
        int index = from;
        while (index < limit)
        {
            if (text[index] == '/' && index + 1 < limit && text[index + 1] == '*')
            {
                depth++;
                index += 2;
            }
            else if (text[index] == '*' && index + 1 < limit && text[index + 1] == '/')
            {
                depth--;
                index += 2;
                if (depth == 0)
                {
                    return index;
                }
            }
            else
            {
                index++;
            }
        }

        return limit;
    }

    private SourceComment Create(SourceText source, int start, int end, CommentKind kind)
    {
        string text = source.Text;
        int lineStart = start;
        while (lineStart > 0 && text[lineStart - 1] != '\n')
        {
            lineStart--;
        }

        string before = text[lineStart..start];
        bool isTrailing = !string.IsNullOrWhiteSpace(before);
        int gap = before.Length - before.TrimEnd().Length;
        return new()
        {
            Start = start,
            End = end,
            Text = text[start..end],
            Kind = kind,
            Line = source.GetLocation(start).Line,
            EndLine = source.GetLocation(Math.Max(start, end - 1)).Line,
            Column = isTrailing ? before.TrimEnd().Length : start - lineStart,
            IsTrailing = isTrailing,
            GapBefore = isTrailing ? gap : 0,
        };
    }
}
