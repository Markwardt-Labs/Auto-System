namespace Markwardt.ControlScript;

/// <summary>
/// A source text with its syntax tree, tokens and comments, and the position helpers tooling needs. The front end leaves comments out of the tree and some node spans stop early, so extents and comments are recovered from the tokens here.
/// </summary>
internal sealed class ParsedSource
{
    /// <summary>
    /// Creates the parsed source.
    /// </summary>
    /// <param name="source">The source text.</param>
    /// <param name="parse">The parse result.</param>
    /// <param name="allTokens">Every token the lexer produced, including layout tokens.</param>
    /// <param name="walker">The syntax walker.</param>
    public ParsedSource(SourceText source, ParseResult parse, IReadOnlyList<SyntaxToken> allTokens, ISyntaxWalker walker)
    {
        Source = source;
        Parse = parse;
        this.walker = walker;
        Tokens = [.. allTokens.Where(token => token.Kind is not (SyntaxTokenKind.NewLine or SyntaxTokenKind.Indent or SyntaxTokenKind.Dedent or SyntaxTokenKind.EndOfFile))];
        lineEnds = new int[Tokens.Count];
        lineStarts = new int[Tokens.Count];
        int groupStart = 0;
        int realIndex = 0;
        foreach (SyntaxToken token in allTokens)
        {
            if (token.Kind is SyntaxTokenKind.NewLine or SyntaxTokenKind.Indent or SyntaxTokenKind.Dedent or SyntaxTokenKind.EndOfFile)
            {
                if (realIndex > groupStart)
                {
                    int end = Tokens[realIndex - 1].Span.End.Offset;
                    for (int index = groupStart; index < realIndex; index++)
                    {
                        lineEnds[index] = end;
                        lineStarts[index] = Tokens[groupStart].Span.Start.Offset;
                    }

                    groupStart = realIndex;
                }

                continue;
            }

            realIndex++;
        }

        for (int index = groupStart; index < Tokens.Count; index++)
        {
            lineEnds[index] = Tokens[^1].Span.End.Offset;
            lineStarts[index] = Tokens[groupStart].Span.Start.Offset;
        }

        Comments = new CommentScanner().Scan(source, Tokens);
    }

    private readonly ISyntaxWalker walker;
    private readonly Dictionary<SyntaxNode, int> ends = new(ReferenceEqualityComparer.Instance);
    private readonly int[] lineEnds;
    private readonly int[] lineStarts;

    /// <summary>
    /// Gets the source text.
    /// </summary>
    public SourceText Source { get; }

    /// <summary>
    /// Gets the parse result.
    /// </summary>
    public ParseResult Parse { get; }

    /// <summary>
    /// Gets the module tree, or null when the text was parsed as something else.
    /// </summary>
    public ModuleSyntax? Tree => Parse.Tree as ModuleSyntax;

    /// <summary>
    /// Gets the diagnostics of the parse.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics => Parse.Diagnostics;

    /// <summary>
    /// Gets a value indicating whether parsing reported an error.
    /// </summary>
    public bool HasErrors => Parse.HasErrors;

    /// <summary>
    /// Gets the real tokens in order, without layout tokens.
    /// </summary>
    public IReadOnlyList<SyntaxToken> Tokens { get; }

    /// <summary>
    /// Gets the comments in order.
    /// </summary>
    public IReadOnlyList<SourceComment> Comments { get; }

    /// <summary>
    /// Finds the index of the first real token that starts at or after an offset.
    /// </summary>
    /// <param name="offset">The offset.</param>
    /// <returns>The index, which equals the token count when there is none.</returns>
    public int TokenIndexAtOrAfter(int offset)
    {
        int low = 0;
        int high = Tokens.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (Tokens[middle].Span.Start.Offset < offset)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>
    /// Finds the last real token that starts before an offset.
    /// </summary>
    /// <param name="offset">The offset.</param>
    /// <returns>The token, or null when there is none.</returns>
    public SyntaxToken? PreviousToken(int offset)
    {
        int index = TokenIndexAtOrAfter(offset) - 1;
        return index >= 0 ? Tokens[index] : null;
    }

    /// <summary>
    /// Finds the first real token with the given text that starts in a range.
    /// </summary>
    /// <param name="start">The first offset to consider.</param>
    /// <param name="limit">The offset after the last position to consider.</param>
    /// <param name="text">The token text.</param>
    /// <returns>The token, or null.</returns>
    public SyntaxToken? FindToken(int start, int limit, string text)
    {
        for (int index = TokenIndexAtOrAfter(start); index < Tokens.Count && Tokens[index].Span.Start.Offset < limit; index++)
        {
            if (Tokens[index].Text == text && Tokens[index].Kind is SyntaxTokenKind.Name or SyntaxTokenKind.Operator)
            {
                return Tokens[index];
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the end offset of the logical line that contains the token starting at or after an offset, which is the end of its last real token.
    /// </summary>
    /// <param name="offset">The offset of a token of the line.</param>
    /// <returns>The end offset, or the offset itself when there is no token.</returns>
    public int LogicalLineEnd(int offset)
    {
        int index = TokenIndexAtOrAfter(offset);
        return index < Tokens.Count ? lineEnds[index] : offset;
    }

    /// <summary>
    /// Gets the start offset of the logical line that contains the token starting at or after an offset, which is the start of its first real token.
    /// </summary>
    /// <param name="offset">The offset of a token of the line.</param>
    /// <returns>The start offset, or the offset itself when there is no token.</returns>
    public int LogicalLineStart(int offset)
    {
        int index = TokenIndexAtOrAfter(offset);
        return index < Tokens.Count ? lineStarts[index] : offset;
    }

    /// <summary>
    /// Checks whether a comment lies between the tokens of a range, which means the range cannot be reprinted without moving it.
    /// </summary>
    /// <param name="start">The first offset.</param>
    /// <param name="end">The offset after the last position.</param>
    /// <returns>True when a comment starts inside the range.</returns>
    public bool HasCommentInside(int start, int end)
        => Comments.Any(comment => comment.Start >= start && comment.Start < end);

    /// <summary>
    /// Gets the end offset of a node, covering everything below it and the tokens that the front end leaves out of some spans.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The end offset.</returns>
    public int End(SyntaxNode node)
    {
        if (ends.TryGetValue(node, out int cached))
        {
            return cached;
        }

        int end = node.Span.End.Offset;
        foreach (SyntaxNode child in walker.Children(node))
        {
            end = Math.Max(end, End(child));
        }

        switch (node)
        {
            case MemberExpressionSyntax member:
                int afterTarget = TokenIndexAtOrAfter(End(member.Target));
                if (afterTarget + 1 < Tokens.Count && Tokens[afterTarget].Kind == SyntaxTokenKind.Operator && Tokens[afterTarget].Text is "." or "?.")
                {
                    end = Math.Max(end, Tokens[afterTarget + 1].Span.End.Offset);
                }

                break;
            case StatementSyntax or NodeItemSyntax:
                end = Math.Max(end, LogicalLineEnd(node.Span.Start.Offset));
                break;
        }

        ends[node] = end;
        return end;
    }

    /// <summary>
    /// Gets the span of a node with its corrected end.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The span.</returns>
    public SourceSpan Extent(SyntaxNode node)
        => Source.GetSpan(node.Span.Start.Offset, End(node));

    /// <summary>
    /// Creates a span from two offsets.
    /// </summary>
    /// <param name="start">The start offset.</param>
    /// <param name="end">The end offset.</param>
    /// <returns>The span.</returns>
    public SourceSpan Span(int start, int end)
        => Source.GetSpan(start, end);

    /// <summary>
    /// Gets the text between two offsets.
    /// </summary>
    /// <param name="start">The start offset.</param>
    /// <param name="end">The end offset.</param>
    /// <returns>The text.</returns>
    public string Slice(int start, int end)
        => Source.Text[start..end];

    /// <summary>
    /// Gets the number of leading spaces of a line.
    /// </summary>
    /// <param name="line">The 1-based line.</param>
    /// <returns>The indentation.</returns>
    public int IndentOf(int line)
    {
        string text = Source.GetLineText(line);
        int count = 0;
        while (count < text.Length && text[count] == ' ')
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// Checks whether a line holds nothing but whitespace.
    /// </summary>
    /// <param name="line">The 1-based line.</param>
    /// <returns>True when the line is blank or does not exist.</returns>
    public bool IsBlank(int line)
        => string.IsNullOrWhiteSpace(Source.GetLineText(line));
}
