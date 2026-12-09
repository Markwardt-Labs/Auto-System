namespace Markwardt.ControlScript;

/// <summary>
/// Reads the token stream of one source text and builds its syntax tree.
/// </summary>
internal interface ISyntaxParser
{
    /// <summary>
    /// Parses the tokens. The first error of each top level construct is reported and parsing resumes at the next top level line.
    /// </summary>
    /// <param name="mode">What to parse the tokens as.</param>
    /// <param name="diagnostics">Receives the syntax errors.</param>
    /// <returns>The tree of the constructs that parsed without error.</returns>
    RootSyntax Parse(ParseMode mode, IDiagnosticCollector diagnostics);
}

/// <inheritdoc />
internal sealed partial class SyntaxParser(IReadOnlyList<SyntaxToken> tokens, SourceText source, IKeywords keywords) : ISyntaxParser
{
    private int position;
    private int newlineSkip;
    private int headerDepth;
    private bool openEnd;
    private int inlineDepth;
    private int expressionStart = -1;
    private SyntaxToken? last;

    private SyntaxToken Current
    {
        get
        {
            if (newlineSkip > 0)
            {
                while (tokens[position].Kind == SyntaxTokenKind.NewLine)
                {
                    position++;
                }
            }

            return tokens[position];
        }
    }

    /// <inheritdoc />
    public RootSyntax Parse(ParseMode mode, IDiagnosticCollector diagnostics)
    {
        SourceSpan whole = source.GetSpan(0, source.Text.Length);

        if (mode == ParseMode.Nodes)
        {
            List<NodeItemSyntax> items = [];
            ParseRootItems(diagnostics, ParseNodeItem, items);
            return new NodeListSyntax { Span = whole, Mode = mode, Items = items };
        }

        List<StatementSyntax> statements = [];
        ParseRootItems(diagnostics, mode == ParseMode.Module ? ParseItem : ParseStatement, statements);
        return new ModuleSyntax { Span = whole, Mode = mode, Statements = statements };
    }

    private void ParseRootItems<TItem>(IDiagnosticCollector diagnostics, Func<TItem> parseItem, List<TItem> items)
    {
        while (Current.Kind != SyntaxTokenKind.EndOfFile)
        {
            int begin = position;

            try
            {
                if (Current.Kind == SyntaxTokenKind.Indent)
                {
                    throw Fail("unexpected indent", Current, Diagnostic.UnexpectedIndent);
                }

                items.Add(parseItem());
                EndItem();
            }
            catch (SyntaxException exception)
            {
                diagnostics.Add(exception.Diagnostic);
                Recover(begin);
            }
        }
    }

    private void Recover(int begin)
    {
        newlineSkip = 0;
        headerDepth = 0;
        openEnd = false;
        inlineDepth = 0;
        int next = Math.Max(position, begin + 1);

        while (next < tokens.Count && !IsTopLevelStart(tokens[next]))
        {
            next++;
        }

        position = Math.Min(next, tokens.Count - 1);
    }

    private bool IsTopLevelStart(SyntaxToken token)
    {
        if (token.Kind == SyntaxTokenKind.EndOfFile)
        {
            return true;
        }

        bool layout = token.Kind is SyntaxTokenKind.NewLine or SyntaxTokenKind.Indent or SyntaxTokenKind.Dedent;
        bool continuation = token.Kind == SyntaxTokenKind.Operator && token.Text is "." or "?." or "|>" or "&&" or "||" or "??";
        return !layout && !continuation && token.IsFirstOnLine && token.LineIndent == 0 && token.BracketDepth == 0;
    }

    private SyntaxToken Peek(int count = 1)
    {
        _ = Current;
        int index = position;

        for (int step = 0; step < count; step++)
        {
            if (tokens[index].Kind == SyntaxTokenKind.EndOfFile)
            {
                break;
            }

            index++;

            if (newlineSkip > 0)
            {
                while (tokens[index].Kind == SyntaxTokenKind.NewLine)
                {
                    index++;
                }
            }
        }

        return tokens[index];
    }

    private SyntaxToken Advance()
    {
        SyntaxToken current = Current;

        if (current.Kind != SyntaxTokenKind.EndOfFile)
        {
            position++;

            if (current.Kind is not (SyntaxTokenKind.NewLine or SyntaxTokenKind.Indent or SyntaxTokenKind.Dedent))
            {
                last = current;
            }
        }

        return current;
    }

    private void SkipLayout()
    {
        if (tokens[position].Kind != SyntaxTokenKind.EndOfFile)
        {
            position++;
        }
    }

    private SourceSpan SpanFrom(SyntaxToken start)
        => last is not null && last.Span.End.Offset >= start.Span.End.Offset ? start.Span.Through(last.Span) : start.Span;

    private bool IsOperator(string text)
        => Current.IsOperator(text);

    private bool IsName(string text)
        => Current.IsName(text);

    private bool IsOperator(SyntaxToken token, string text)
        => token.IsOperator(text);

    private bool IsName(SyntaxToken token, string text)
        => token.IsName(text);

    private bool IsEndOfStatement()
        => Current.Kind is SyntaxTokenKind.NewLine or SyntaxTokenKind.Dedent or SyntaxTokenKind.EndOfFile;

    private string Describe(SyntaxToken token)
        => token.Kind switch
        {
            SyntaxTokenKind.NewLine => "end of line",
            SyntaxTokenKind.Indent => "an indent",
            SyntaxTokenKind.Dedent => "a dedent",
            SyntaxTokenKind.EndOfFile => "end of file",
            SyntaxTokenKind.Name => keywords.IsReserved(token.Text) ? $"keyword '{token.Text}'" : $"name '{token.Text}'",
            SyntaxTokenKind.Operator => $"'{token.Text}'",
            SyntaxTokenKind.String or SyntaxTokenKind.RawString => "a string literal",
            SyntaxTokenKind.Command => "a command literal",
            SyntaxTokenKind.Integer or SyntaxTokenKind.Float => $"number {token.Text}",
            SyntaxTokenKind.Duration => $"duration {token.Text}",
            SyntaxTokenKind.Percent => $"percent {token.Text}",
            SyntaxTokenKind.Color => $"color {token.Text}",
            _ => token.Text,
        };

    private SyntaxException Fail(string message, SyntaxToken? at = null, string? code = null, string? hint = null)
        => new(new()
        {
            Code = code ?? Diagnostic.SyntaxError,
            Message = message,
            Span = (at ?? Current).Span,
            Hint = hint,
        });

    private SyntaxException FailExpectedEndOfLine()
    {
        string message = $"expected end of line but found {Describe(Current)}";
        SyntaxToken? previous = position > 0 ? tokens[position - 1] : null;

        if (previous is { Kind: SyntaxTokenKind.Name, Text: "slot", IsFirstOnLine: true } && Current.Kind == SyntaxTokenKind.Name)
        {
            return Fail($"'slot {Current.Text}' is only allowed inside a node body", previous, hint: "write slots in the body of a window or component, or in the body of a component usage");
        }

        if (previous is { Kind: SyntaxTokenKind.Name })
        {
            string? advice = previous.Text switch
            {
                "await" => "`await` is not part of the language; use `task.Wait()`",
                "spawn" or "async" => $"`{previous.Text}` is not part of the language; use `Task.Start(action, ...arguments)`",
                _ => null,
            };

            if (advice is not null)
            {
                return Fail($"{message}: {advice}", previous, Diagnostic.AwaitHabit, advice);
            }
        }

        return Fail(message);
    }

    private SyntaxToken ExpectOperator(string text, string? description = null)
        => IsOperator(text) ? Advance() : throw Fail($"expected {description ?? $"'{text}'"} but found {Describe(Current)}");

    private SyntaxToken ExpectKeyword(string text)
        => IsName(text) ? Advance() : throw Fail($"expected '{text}' but found {Describe(Current)}");

    private SyntaxToken ExpectName(string description = "a name")
    {
        SyntaxToken current = Current;

        if (current.Kind != SyntaxTokenKind.Name || keywords.IsReserved(current.Text))
        {
            throw Fail($"expected {description} but found {Describe(current)}");
        }

        return Advance();
    }

    private ParserContext Enter(int newNewlineSkip)
    {
        ParserContext saved = new() { NewlineSkip = newlineSkip, HeaderDepth = headerDepth, OpenEnd = openEnd };
        newlineSkip = newNewlineSkip;
        headerDepth = 0;
        openEnd = false;
        return saved;
    }

    private void Leave(ParserContext saved)
    {
        newlineSkip = saved.NewlineSkip;
        headerDepth = saved.HeaderDepth;
        openEnd = saved.OpenEnd;
    }

    private void EndItem()
    {
        SyntaxToken current = Current;

        if (current.Kind == SyntaxTokenKind.NewLine)
        {
            SkipLayout();

            if (Current.Kind == SyntaxTokenKind.Indent)
            {
                throw Fail("unexpected indent: the previous line does not open a block here", Current, Diagnostic.UnexpectedIndent);
            }

            return;
        }

        if (current.Kind is SyntaxTokenKind.EndOfFile or SyntaxTokenKind.Dedent)
        {
            return;
        }

        if (position > 0 && tokens[position - 1].Kind == SyntaxTokenKind.Dedent)
        {
            return;
        }

        if (current.Kind == SyntaxTokenKind.Indent)
        {
            throw Fail("unexpected indent", current, Diagnostic.UnexpectedIndent);
        }

        throw FailExpectedEndOfLine();
    }

    private ParsedBlock<TItem> ParseBlock<TItem>(Func<TItem> parseItem, string description = "block")
    {
        if (inlineDepth > 0)
        {
            throw Fail("an inline body (=> or then) is a single statement and cannot contain a nested block");
        }

        if (Current.Kind != SyntaxTokenKind.NewLine)
        {
            throw Fail($"expected a new line and an indented block but found {Describe(Current)}");
        }

        SkipLayout();

        if (Current.Kind != SyntaxTokenKind.Indent)
        {
            throw Fail($"expected an indented block ({description}) but found {Describe(Current)}");
        }

        SkipLayout();
        SyntaxToken first = Current;
        List<TItem> items = [];

        while (true)
        {
            items.Add(parseItem());
            EndItem();

            if (Current.Kind == SyntaxTokenKind.Dedent)
            {
                break;
            }

            if (Current.Kind == SyntaxTokenKind.EndOfFile)
            {
                throw Fail("unexpected end of file in block");
            }
        }

        SkipLayout();
        return new() { Items = items, Span = SpanFrom(first) };
    }

    private bool BlockFollows()
        => Current.Kind == SyntaxTokenKind.NewLine && Peek().Kind == SyntaxTokenKind.Indent;

    private BodySyntax ParseBody()
        => IsOperator("=>") ? ParseInlineBody() : ParseBlockBody();

    private BodySyntax ParseInlineBody()
    {
        Advance();
        return ParseInlineStatement();
    }

    private BodySyntax ParseInlineStatement()
    {
        SyntaxToken start = Current;
        inlineDepth++;
        StatementSyntax statement = ParseStatement();
        inlineDepth--;
        return new() { Span = SpanFrom(start), Statements = [statement], IsInline = true };
    }

    private BodySyntax ParseBlockBody()
    {
        ParsedBlock<StatementSyntax> block = ParseBlock(ParseStatement);
        return new() { Span = block.Span, Statements = block.Items };
    }

    private StatementSyntax ParseItem()
    {
        SyntaxToken current = Current;

        if (current.IsOperator("@"))
        {
            return ParseFunction(true);
        }

        if (current.Kind != SyntaxTokenKind.Name)
        {
            return ParseStatement();
        }

        SyntaxToken next = Peek();
        bool namedEntity = next.Kind == SyntaxTokenKind.Name && !keywords.IsReserved(next.Text);

        switch (current.Text)
        {
            case "import":
                return ParseImport();
            case "private":
                return ParsePrivateItem();
            case "function":
                return ParseFunction(true);
            case "on":
                return ParseHandler();
            case "application" when next.Kind == SyntaxTokenKind.NewLine:
                return ParseApplication();
            case "tray" when next.Kind == SyntaxTokenKind.NewLine:
                return ParseEntity();
            case "style" when IsStyleStart(next):
                return ParseEntity();
            case "window" or "component" or "enumeration" or "record" or "style" or "theme" or "timer" or "service" or "tray" or "test" when namedEntity:
                return ParseEntity();
            default:
                return ParseStatement();
        }
    }

    private StatementSyntax ParsePrivateItem()
    {
        SyntaxToken start = Current;
        SyntaxToken next = Peek();

        if (next.Kind == SyntaxTokenKind.Name)
        {
            switch (next.Text)
            {
                case "function":
                    return ParseFunction(true);
                case "let" or "constant" or "state" or "derive":
                    Advance();
                    return ParseDeclaration(start, true);
                case "window" or "component" or "enumeration" or "record" or "style" or "theme" or "timer" or "service" or "tray":
                    return ParseEntity();
            }
        }

        throw Fail($"'private' must be followed by a declaration or entity (not {Describe(next)})", start, Diagnostic.MisplacedPrivate);
    }

    private ImportSyntax ParseImport()
    {
        SyntaxToken start = Advance();

        if (Current.Kind == SyntaxTokenKind.String)
        {
            string path = ParseImportPath();
            string? alias = null;

            if (IsName("as"))
            {
                Advance();
                alias = ExpectName().Text;
            }

            return new() { Span = SpanFrom(start), Path = path, Alias = alias };
        }

        if (IsName("styles") && IsName(Peek(), "from"))
        {
            return ParseStyleRequest(start);
        }

        List<ImportNameSyntax> names = [ParseImportName()];

        while (IsOperator(","))
        {
            Advance();
            names.Add(ParseImportName());
        }

        if (names is [{ Name: "styles", Alias: null }] && Current.Kind == SyntaxTokenKind.String)
        {
            throw Fail("expected 'from' before the path of a style request", hint: "write 'import styles from \"path\"'");
        }

        ExpectKeyword("from");
        return new() { Span = SpanFrom(start), Path = ParseImportPath(), Names = names };
    }

    private ImportSyntax ParseStyleRequest(SyntaxToken start)
    {
        Advance();
        Advance();
        string path = ParseImportPath();

        if (IsName("as") || IsOperator(","))
        {
            throw Fail("a style request imports no names", hint: "write a second import for the names, as in 'import \"path\" as Kit'");
        }

        return new() { Span = SpanFrom(start), Path = path, IsStyleRequest = true };
    }

    private ImportNameSyntax ParseImportName()
    {
        SyntaxToken name = ExpectName("an imported name");
        string? alias = null;

        if (IsName("as"))
        {
            Advance();
            alias = ExpectName().Text;
        }

        return new() { Span = SpanFrom(name), Name = name.Text, Alias = alias };
    }

    private string ParseImportPath()
        => ParsePlainString("an import path string", "import paths must be string literals (no interpolation) so tooling can resolve them");

    private string ParsePlainString(string expected, string interpolationMessage)
    {
        SyntaxToken current = Current;

        if (current.Kind != SyntaxTokenKind.String)
        {
            throw Fail($"expected {expected} but found {Describe(current)}");
        }

        if (current.Parts.Any(part => part is InterpolationTokenPart))
        {
            throw Fail(interpolationMessage, current);
        }

        Advance();
        return string.Concat(current.Parts.OfType<TextTokenPart>().Select(part => part.Text));
    }
}
