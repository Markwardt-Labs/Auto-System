namespace Markwardt.ControlScript;

/// <summary>
/// Formats one parsed source: it walks the tree, prints every construct as a layout document, and weaves the comments and blank lines of the original back in.
/// </summary>
/// <param name="parsed">The parsed source.</param>
/// <param name="docs">Builds the documents.</param>
/// <param name="printer">Prints the documents.</param>
internal sealed partial class FormatSession(ParsedSource parsed, IDocBuilder docs, IDocPrinter printer)
{
    private readonly int lineLimit = 100;
    private readonly List<string> lines = [];
    private readonly Dictionary<int, int> levelColumns = [];
    private int commentIndex;
    private int verbatimStart;
    private int verbatimEnd;
    private int lastLevel;
    private bool afterHeader;

    /// <summary>
    /// Formats the source.
    /// </summary>
    /// <returns>The formatted text, ending in a newline unless it is empty.</returns>
    public string Run()
    {
        ModuleSyntax tree = parsed.Tree ?? throw new InvalidOperationException("The source was not parsed as a module");
        EmitStatements(tree.Statements, 0);
        FlushComments(int.MaxValue, 0, 0);
        return lines.Count == 0 ? string.Empty : string.Join('\n', lines) + "\n";
    }

    private int LineStart(SyntaxNode node)
        => parsed.LogicalLineStart(node.Span.Start.Offset);

    private int LineOf(int offset)
        => parsed.Source.GetLocation(offset).Line;

    private int SourceIndent(int offset)
        => parsed.IndentOf(LineOf(offset));

    private bool NeedsVerbatim(int offset)
    {
        int start = parsed.LogicalLineStart(offset);
        int end = parsed.LogicalLineEnd(offset);
        if (parsed.HasCommentInside(start, end))
        {
            return true;
        }

        for (int index = parsed.TokenIndexAtOrAfter(start); index < parsed.Tokens.Count && parsed.Tokens[index].Span.Start.Offset < end; index++)
        {
            SyntaxToken token = parsed.Tokens[index];
            if (token.Kind is SyntaxTokenKind.String or SyntaxTokenKind.RawString or SyntaxTokenKind.Command && parsed.Slice(token.Span.Start.Offset, token.Span.End.Offset).Contains('\n'))
            {
                return true;
            }
        }

        return false;
    }

    private string Verbatim(int offset, int level)
    {
        int start = parsed.LogicalLineStart(offset);
        int end = parsed.LogicalLineEnd(offset);
        (verbatimStart, verbatimEnd) = (start, end);
        string text = parsed.Slice(start, end);
        int delta = level * 2 - SourceIndent(start);
        return Shift(text, delta);
    }

    private string Shift(string text, int delta)
    {
        string[] parts = text.Split('\n');
        for (int index = 1; index < parts.Length; index++)
        {
            string part = parts[index];
            if (part.Length == 0)
            {
                continue;
            }

            if (delta >= 0)
            {
                parts[index] = new string(' ', delta) + part;
            }
            else
            {
                int leading = 0;
                while (leading < part.Length && leading < -delta && part[leading] == ' ')
                {
                    leading++;
                }

                parts[index] = part[leading..];
            }
        }

        return string.Join('\n', parts);
    }

    private void Emit(int level, string text, int offset, bool opensBlock = false, bool allowBlank = true)
    {
        int line = LineOf(offset);
        bool ownLine = string.IsNullOrWhiteSpace(parsed.Source.GetLineText(line)[..(parsed.Source.GetLocation(offset).Column - 1)]);
        if (ownLine)
        {
            levelColumns[level] = parsed.IndentOf(line);
        }
        else
        {
            levelColumns.Remove(level);
        }

        FlushComments(offset, level, parsed.IndentOf(line));
        bool blank = allowBlank && ownLine && !afterHeader && lines.Count > 0 && parsed.IsBlank(line - 1);
        AddLines(level, text, blank);
        afterHeader = opensBlock;
        lastLevel = level;
    }

    private void AddLines(int level, string text, bool blank)
    {
        if (blank && lines.Count > 0 && lines[^1].Length > 0)
        {
            lines.Add(string.Empty);
        }

        string[] parts = text.Split('\n');
        lines.Add(new string(' ', level * 2) + parts[0]);
        for (int index = 1; index < parts.Length; index++)
        {
            lines.Add(parts[index]);
        }
    }

    private void EmitDoc(int level, Doc doc, int offset, bool opensBlock = false, bool allowBlank = true)
    {
        if (NeedsVerbatim(offset))
        {
            Emit(level, Verbatim(offset, level), parsed.LogicalLineStart(offset), opensBlock, allowBlank);
            return;
        }

        Emit(level, printer.Print(doc, level * 2, lineLimit), offset, opensBlock, allowBlank);
    }

    private void FlushComments(int offset, int level, int column)
    {
        while (commentIndex < parsed.Comments.Count && parsed.Comments[commentIndex].Start < offset)
        {
            SourceComment comment = parsed.Comments[commentIndex++];
            if (comment.Start >= verbatimStart && comment.Start < verbatimEnd)
            {
                continue;
            }

            if (comment.IsTrailing && lines.Count > 0)
            {
                lines[^1] += new string(' ', Math.Max(1, comment.GapBefore)) + CommentText(comment, 0);
                continue;
            }

            int target = ChooseLevel(comment, level);
            bool blank = !afterHeader && lines.Count > 0 && comment.Line > 1 && parsed.IsBlank(comment.Line - 1);
            AddLines(target, CommentText(comment, target), blank);
            afterHeader = false;
        }
    }

    private int ChooseLevel(SourceComment comment, int nextLevel)
    {
        int low = Math.Min(lastLevel, nextLevel);
        int high = Math.Max(lastLevel, nextLevel);
        int chosen = low;
        for (int level = low; level <= high; level++)
        {
            if (levelColumns.TryGetValue(level, out int column) && column <= comment.Column)
            {
                chosen = level;
            }
        }

        return chosen;
    }

    private string CommentText(SourceComment comment, int level)
    {
        string text = comment.Text.TrimEnd();
        if (comment.Kind == CommentKind.Block && text.Contains('\n'))
        {
            return Shift(text, level * 2 - comment.Column);
        }

        return text;
    }
}
