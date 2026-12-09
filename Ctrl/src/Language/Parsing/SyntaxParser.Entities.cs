namespace Markwardt.ControlScript;

internal sealed partial class SyntaxParser
{
    private ApplicationSyntax ParseApplication()
    {
        SyntaxToken start = Advance();
        ParsedBlock<PropertyItemSyntax> block = ParseBlock(ParseProperty, "propertyBlock");
        return new() { Span = SpanFrom(start), Properties = block.Items, Documentation = start.Documentation };
    }

    private StatementSyntax ParseEntity()
    {
        SyntaxToken start = Current;
        bool isPrivate = false;

        if (IsName("private"))
        {
            Advance();
            isPrivate = true;
        }

        SyntaxToken keyword = Advance();

        if (keyword.Text == "style")
        {
            return ParseStyle(start, isPrivate);
        }

        SyntaxToken name = ExpectName("an entity name");

        return keyword.Text switch
        {
            "window" => ParseWindow(start, isPrivate, name),
            "component" => ParseComponent(start, isPrivate, name),
            "enumeration" => ParseEnumeration(start, isPrivate, name),
            "record" => ParseRecord(start, isPrivate, name),
            "theme" => ParseTheme(start, isPrivate, name),
            "timer" => ParseTimer(start, isPrivate, name),
            "service" => ParseService(start, isPrivate, name),
            "tray" => ParseTray(start, isPrivate, name),
            _ => ParseTest(start, name),
        };
    }

    private WindowSyntax ParseWindow(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        IReadOnlyList<ParameterSyntax> parameters = IsOperator("(") ? ParseParameters() : [];
        bool isHidden = false;

        if (IsName("hidden"))
        {
            Advance();
            isHidden = true;
        }

        IReadOnlyList<NodeItemSyntax> items = BlockFollows() ? ParseBlock(ParseNodeItem, "nodeBlock").Items : [];
        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            Parameters = parameters,
            IsHidden = isHidden,
            Items = items,
            Documentation = start.Documentation,
        };
    }

    private ComponentSyntax ParseComponent(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        IReadOnlyList<ParameterSyntax> parameters = IsOperator("(") ? ParseParameters() : [];
        ParsedBlock<NodeItemSyntax> block = ParseBlock(ParseNodeItem, "nodeBlock");
        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            Parameters = parameters,
            Items = block.Items,
            Documentation = start.Documentation,
        };
    }

    private EnumerationSyntax ParseEnumeration(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        if (inlineDepth > 0)
        {
            throw Fail("block not allowed in inline body");
        }

        if (Current.Kind != SyntaxTokenKind.NewLine)
        {
            throw Fail($"expected a new line and an indented block but found {Describe(Current)}");
        }

        SkipLayout();

        if (Current.Kind != SyntaxTokenKind.Indent)
        {
            throw Fail("expected an indented list of enumeration members", Current);
        }

        SkipLayout();
        List<EnumerationMemberSyntax> members = [];

        while (true)
        {
            members.Add(ParseEnumerationMember());

            if (IsOperator(","))
            {
                Advance();
                continue;
            }

            if (Current.Kind == SyntaxTokenKind.NewLine)
            {
                SkipLayout();

                if (Current.Kind == SyntaxTokenKind.Indent)
                {
                    throw Fail("unexpected indent", Current, Diagnostic.UnexpectedIndent);
                }

                continue;
            }

            if (Current.Kind == SyntaxTokenKind.Dedent)
            {
                break;
            }

            throw Fail($"expected ',' or end of line after enumeration member but found {Describe(Current)}");
        }

        SkipLayout();
        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            Members = members,
            Documentation = start.Documentation,
        };
    }

    private EnumerationMemberSyntax ParseEnumerationMember()
    {
        SyntaxToken name = ExpectName("an enumeration member name");
        LiteralSyntax? value = null;

        if (IsOperator("="))
        {
            Advance();
            SyntaxToken sign = Current;
            bool negative = false;

            if (IsOperator("-"))
            {
                Advance();
                negative = true;
            }

            SyntaxToken literal = Current;
            bool isNumber = literal.Kind is SyntaxTokenKind.Integer or SyntaxTokenKind.Float;
            bool isString = literal.Kind is SyntaxTokenKind.String or SyntaxTokenKind.RawString && !negative;

            if (!isNumber && !isString)
            {
                throw Fail($"an enumeration member value must be an integer, float or string literal, found {Describe(literal)}");
            }

            if (literal.Parts.Any(part => part is InterpolationTokenPart))
            {
                throw Fail("an enumeration member value cannot be an interpolated string", literal);
            }

            value = isNumber ? ParseNumber(sign, negative) : ParseLiteral();
        }

        return new() { Span = SpanFrom(name), Name = name.Text, Value = value, Documentation = name.Documentation };
    }

    private RecordSyntax ParseRecord(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        ParsedBlock<RecordFieldSyntax> block = ParseBlock(ParseRecordField, "fields");
        RecordFieldSyntax[] keyed = [.. block.Items.Where(field => field.IsKey)];

        if (keyed.Length > 1)
        {
            throw new SyntaxException(new()
            {
                Code = Diagnostic.DuplicateKey,
                Message = "only one field of a record may be marked 'key'",
                Span = keyed[1].Span,
            });
        }

        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            Fields = block.Items,
            Documentation = start.Documentation,
        };
    }

    private RecordFieldSyntax ParseRecordField()
    {
        SyntaxToken name = ExpectName("a field name");
        ExpectOperator(":");
        TypeSyntax type = ParseType();
        RejectArrowAfterType(type);
        bool isKey = false;
        ExpressionSyntax? defaultValue = null;
        string? formerName = null;

        if (IsName("key"))
        {
            Advance();
            isKey = true;
        }

        if (IsOperator("="))
        {
            Advance();
            defaultValue = ParseExpression();
        }

        if (IsName("formerly"))
        {
            Advance();
            formerName = ExpectName().Text;
        }

        return new()
        {
            Span = SpanFrom(name),
            Name = name.Text,
            Type = type,
            IsKey = isKey,
            Default = defaultValue,
            FormerName = formerName,
            Documentation = name.Documentation,
        };
    }

    private StyleSyntax ParseStyle(SyntaxToken start, bool isPrivate)
    {
        string? name = null;

        if (!IsName("for"))
        {
            name = ExpectName("a style name or 'for'").Text;
        }

        if (name == "extends" && IsNameToken(Current))
        {
            throw Fail("a style needs a name or 'for' before 'extends'", hint: "write 'style Name extends Base' or 'style for Button extends Base'");
        }

        string? widget = null;

        if (IsName("for"))
        {
            Advance();
            widget = ParseQualifiedName("a widget name").Name;
        }

        IReadOnlyList<QualifiedNameSyntax> bases = IsName("extends") ? ParseStyleBases(widget) : [];

        if (bases.Count == 0 && (IsOperator(":") || IsOperator("(")))
        {
            throw Fail($"expected a new line and an indented block but found {Describe(Current)}", hint: "to build on another style write 'extends Base' after the name");
        }

        IReadOnlyList<NodeItemSyntax> items = bases.Count == 0 || BlockFollows() ? ParseBlock(ParseStyleItem, "styleBlock").Items : [];
        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name,
            ForWidget = widget,
            Extends = bases,
            Items = items,
            Documentation = start.Documentation,
        };
    }

    private List<QualifiedNameSyntax> ParseStyleBases(string? widget)
    {
        Advance();
        List<QualifiedNameSyntax> bases = [ParseBaseName("the name of a style after 'extends'", "list the styles to build on, as in 'style Pill extends Rounded'")];

        while (IsOperator(","))
        {
            Advance();
            bases.Add(ParseBaseName("the name of a style after ','", "remove the trailing ','"));
        }

        if (IsName("for"))
        {
            throw Fail("'for' comes before 'extends'", hint: widget is null ? "write 'style Name for Button extends Base'" : "a style has a single 'for'");
        }

        if (IsNameToken(Current))
        {
            throw Fail($"expected ',' or end of line after a base style but found {Describe(Current)}", hint: "separate several base styles with ','");
        }

        return bases;
    }

    private QualifiedNameSyntax ParseBaseName(string description, string hint)
        => IsNameToken(Current) ? ParseQualifiedName(description) : throw Fail($"expected {description} but found {Describe(Current)}", hint: hint);

    private QualifiedNameSyntax ParseQualifiedName(string description)
    {
        SyntaxToken start = ExpectName(description);
        string name = ParseQualifiedTail(start.Text);
        return new() { Name = name, Span = SpanFrom(start) };
    }

    private string ParseQualifiedTail(string first)
    {
        string name = first;

        while (IsOperator(".") && !Current.HasSpaceBefore && IsNameToken(Peek()) && !Peek().HasSpaceBefore)
        {
            Advance();
            name += "." + Advance().Text;
        }

        if (IsOperator(".") && !Current.HasSpaceBefore)
        {
            throw Fail("expected a name directly after '.' in a qualified name", hint: "the dots of a qualified name touch both names, as in Kit.Card");
        }

        return name;
    }

    private NodeItemSyntax ParseStyleItem()
    {
        SyntaxToken current = Current;

        if (current.Kind != SyntaxTokenKind.Name || keywords.IsReserved(current.Text) || !IsAloneOnLine())
        {
            return ParseProperty();
        }

        return keywords.IsStateBlockName(current.Text) ? ParseStateBlock() : ParsePartBlock();
    }

    private PartBlockSyntax ParsePartBlock()
    {
        SyntaxToken name = Advance();
        ParsedBlock<NodeItemSyntax> block = ParseBlock(ParsePartItem, "partBlock");
        return new() { Span = SpanFrom(name), Name = name.Text, Items = block.Items };
    }

    private NodeItemSyntax ParsePartItem()
        => Current.Kind == SyntaxTokenKind.Name && keywords.IsStateBlockName(Current.Text) && IsAloneOnLine()
            ? ParseStateBlock()
            : ParseProperty();

    private bool IsAloneOnLine()
        => Peek().Kind is SyntaxTokenKind.NewLine or SyntaxTokenKind.Dedent or SyntaxTokenKind.EndOfFile;

    private bool IsStyleStart(SyntaxToken next)
        => next.Kind == SyntaxTokenKind.Name && (IsName(next, "for") ? IsNameToken(Peek(2)) : !keywords.IsReserved(next.Text));

    private bool IsNameToken(SyntaxToken token)
        => token.Kind == SyntaxTokenKind.Name && !keywords.IsReserved(token.Text);

    private SyntaxNode ParseThemeItem()
    {
        if (IsName("private"))
        {
            throw Fail("'private' is only allowed on top-level items", Current, Diagnostic.MisplacedPrivate);
        }

        if (IsName("style") && IsStyleStart(Peek()))
        {
            SyntaxToken start = Advance();
            return ParseStyle(start, false);
        }

        return ParseProperty();
    }

    private ThemeSyntax ParseTheme(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        string? extends = null;

        if (IsName("extends"))
        {
            Advance();
            extends = ParseBaseName("a theme name after 'extends'", "name the theme to build on, such as Dark or Light").Name;
        }

        ParsedBlock<SyntaxNode> block = ParseBlock(ParseThemeItem, "themeBlock");
        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            Extends = extends,
            Properties = [.. block.Items.OfType<PropertyItemSyntax>()],
            Styles = [.. block.Items.OfType<StyleSyntax>()],
            Documentation = start.Documentation,
        };
    }

    private TimerSyntax ParseTimer(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        if (!(IsName("every") || IsName("after")))
        {
            throw Fail($"expected 'every' or 'after' but found {Describe(Current)}");
        }

        TimerMode mode = Advance().Text == "every" ? TimerMode.Every : TimerMode.After;
        ExpressionSyntax interval = ParseHeaderExpression();
        bool isPaused = false;

        if (IsName("paused"))
        {
            Advance();
            isPaused = true;
        }

        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            Mode = mode,
            Interval = interval,
            IsPaused = isPaused,
            Body = ParseBody(),
            Documentation = start.Documentation,
        };
    }

    private ServiceSyntax ParseService(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        bool hasRestart = false;
        ExpressionSyntax? delay = null;

        if (IsName("restart"))
        {
            Advance();
            hasRestart = true;

            if (!IsOperator("=>") && Current.Kind != SyntaxTokenKind.NewLine)
            {
                delay = ParseHeaderExpression();
            }
        }

        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            HasRestart = hasRestart,
            RestartDelay = delay,
            Body = ParseBody(),
            Documentation = start.Documentation,
        };
    }

    private TraySyntax ParseTray(SyntaxToken start, bool isPrivate, SyntaxToken name)
    {
        ParsedBlock<NodeItemSyntax> block = ParseBlock(ParseNodeItem, "nodeBlock");
        return new()
        {
            Span = SpanFrom(start),
            IsPrivate = isPrivate,
            Name = name.Text,
            Items = block.Items,
            Documentation = start.Documentation,
        };
    }

    private TestSyntax ParseTest(SyntaxToken start, SyntaxToken name)
        => new() { Span = SpanFrom(start), Name = name.Text, Body = ParseBody(), Documentation = start.Documentation };

    private HandlerSyntax ParseHandler()
    {
        SyntaxToken start = Advance();
        SyntaxToken eventName = ExpectName("an event name");
        IReadOnlyList<ParameterSyntax> parameters = IsOperator("(") ? ParseParameters() : [];
        return new() { Span = SpanFrom(start), EventName = eventName.Text, Parameters = parameters, Body = ParseBody() };
    }

    private FunctionDeclarationSyntax ParseFunction(bool allowPrivate)
    {
        SyntaxToken start = Current;
        List<AnnotationSyntax> annotations = [];

        while (IsOperator("@"))
        {
            annotations.Add(ParseAnnotation());

            if (Current.Kind != SyntaxTokenKind.NewLine)
            {
                throw Fail($"expected end of line after annotation but found {Describe(Current)}");
            }

            SkipLayout();
        }

        bool isPrivate = false;

        if (IsName("private"))
        {
            if (!allowPrivate)
            {
                throw Fail("'private' is only allowed on top-level items", Current, Diagnostic.MisplacedPrivate);
            }

            Advance();
            isPrivate = true;
        }

        ExpectKeyword("function");
        SyntaxToken name = ExpectName("a function name");
        IReadOnlyList<ParameterSyntax> parameters = ParseParameters();
        TypeSyntax? returnType = null;

        if (IsOperator("->"))
        {
            Advance();
            returnType = ParseType();
        }

        return new()
        {
            Span = SpanFrom(start),
            Annotations = annotations,
            IsPrivate = isPrivate,
            Name = name.Text,
            Parameters = parameters,
            ReturnType = returnType,
            Body = ParseBody(),
            Documentation = start.Documentation,
        };
    }

    private AnnotationSyntax ParseAnnotation()
    {
        SyntaxToken at = Advance();
        SyntaxToken name = ExpectName("an annotation name");
        IReadOnlyList<ArgumentSyntax> arguments = IsOperator("(") && !Current.HasSpaceBefore ? ParseArguments(null) : [];
        return new() { Span = SpanFrom(at), Name = name.Text, Arguments = arguments };
    }
}
