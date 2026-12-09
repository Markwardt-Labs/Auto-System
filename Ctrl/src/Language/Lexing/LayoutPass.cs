namespace Markwardt.ControlScript;

/// <summary>
/// Inserts the newline, indent and dedent tokens that give indentation its meaning.
/// </summary>
internal interface ILayoutPass
{
    /// <summary>
    /// Applies the layout rules to raw tokens.
    /// </summary>
    /// <param name="source">The source the tokens come from.</param>
    /// <param name="raw">The raw tokens in source order.</param>
    /// <param name="diagnostics">Receives indentation errors.</param>
    /// <param name="failedAt">The offset where scanning stopped on an error, or null.</param>
    /// <returns>The tokens with layout tokens inserted, ending with an end of file token, cut at the first error.</returns>
    LexResult Apply(SourceText source, IReadOnlyList<SyntaxToken> raw, IDiagnosticCollector diagnostics, int? failedAt = null);
}

/// <inheritdoc />
internal sealed class LayoutPass : ILayoutPass
{
    private readonly HashSet<string> continuesLine =
    [
        "+", "-", "*", "/", "%", "**", "..", "..=", "==", "!=", "&&", "||", "??", "|>", ",", ".", "?.", "|", ":",
    ];

    private readonly HashSet<string> continuesFromStart = [".", "?.", "|>", "&&", "||", "??"];

    /// <inheritdoc />
    public LexResult Apply(SourceText source, IReadOnlyList<SyntaxToken> raw, IDiagnosticCollector diagnostics, int? failedAt = null)
    {
        List<SyntaxToken> output = new(raw.Count + 16);
        Stack<int> indents = [];
        indents.Push(0);
        SyntaxToken? previous = null;
        int? stoppedAt = failedAt;

        foreach (SyntaxToken token in raw)
        {
            if (token.IsFirstOnLine)
            {
                Diagnostic? error = previous is null
                    ? CheckFirstLine(token)
                    : LayLine(token, previous, output, indents);

                if (error is not null)
                {
                    diagnostics.Add(error);
                    stoppedAt = error.Span.Start.Offset;
                    break;
                }
            }

            output.Add(token);
            previous = token;
        }

        SyntaxToken end = new()
        {
            Kind = SyntaxTokenKind.EndOfFile,
            Text = "EndOfFile",
            Span = Point(source, stoppedAt ?? source.Text.Length),
        };

        while (indents.Count > 1)
        {
            indents.Pop();
            output.Add(end with { Kind = SyntaxTokenKind.Dedent, Text = "Dedent" });
        }

        output.Add(end);
        return new() { Tokens = output, FailedAt = stoppedAt };
    }

    private SourceSpan Point(SourceText source, int offset)
        => source.GetSpan(offset, offset);

    private SyntaxToken Synthetic(SyntaxTokenKind kind, SyntaxToken at)
        => new() { Kind = kind, Text = kind.ToString(), Span = at.Span with { End = at.Span.Start } };

    private Diagnostic? CheckFirstLine(SyntaxToken token)
        => token.LineIndent > 0
            ? new() { Code = Diagnostic.UnexpectedIndent, Message = "unexpected indent at the start of the file", Span = token.Span }
            : null;

    private Diagnostic? LayLine(SyntaxToken token, SyntaxToken previous, List<SyntaxToken> output, Stack<int> indents)
    {
        bool continues = EndsContinuation(previous) || StartsContinuation(token) || (token.BracketDepth > 0 && previous.IsOperator("=>"));

        if (token.BracketDepth > 0)
        {
            bool afterOpen = previous.Kind == SyntaxTokenKind.Operator && previous.Text is "(" or "[" or "?[";
            bool beforeClose = token.Kind == SyntaxTokenKind.Operator && token.Text is ")" or "]";

            if (!(afterOpen || beforeClose || continues))
            {
                output.Add(Synthetic(SyntaxTokenKind.NewLine, token));
            }

            return null;
        }

        if (continues)
        {
            return null;
        }

        int indent = token.LineIndent;
        int top = indents.Peek();

        if (indent == top)
        {
            output.Add(Synthetic(SyntaxTokenKind.NewLine, token));
            return null;
        }

        if (indent > top)
        {
            output.Add(Synthetic(SyntaxTokenKind.NewLine, token));
            output.Add(Synthetic(SyntaxTokenKind.Indent, token));
            indents.Push(indent);
            return null;
        }

        while (indents.Peek() > indent)
        {
            indents.Pop();
            output.Add(Synthetic(SyntaxTokenKind.Dedent, token));
        }

        return indents.Peek() == indent
            ? null
            : new() { Code = Diagnostic.InconsistentDedent, Message = $"dedent to indentation {indent}, which no enclosing block uses", Span = token.Span };
    }

    private bool EndsContinuation(SyntaxToken token)
        => (token.Kind == SyntaxTokenKind.Operator && continuesLine.Contains(token.Text))
            || (token.Kind == SyntaxTokenKind.Name && token.Text is "in" or "is");

    private bool StartsContinuation(SyntaxToken token)
        => token.Kind == SyntaxTokenKind.Operator && continuesFromStart.Contains(token.Text);
}
