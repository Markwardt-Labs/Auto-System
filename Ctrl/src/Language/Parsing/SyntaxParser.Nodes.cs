namespace Markwardt.ControlScript;

internal sealed partial class SyntaxParser
{
    private NodeItemSyntax ParseNodeItem()
    {
        SyntaxToken current = Current;

        if (current.IsOperator("@"))
        {
            return Wrap(ParseFunction(false));
        }

        if (current.Kind != SyntaxTokenKind.Name)
        {
            throw Fail($"expected a node item (property, node, handler, ...) but found {Describe(current)}");
        }

        SyntaxToken next = Peek();

        switch (current.Text)
        {
            case "on":
                return Wrap(ParseHandler());
            case "shortcut":
                return ParseShortcut();
            case "if":
                return ParseNodeIf();
            case "for":
                return ParseNodeFor();
            case "match":
                return ParseNodeMatch();
            case "let" or "constant" or "state" or "derive":
                return Wrap(ParseDeclaration(current, false));
            case "function":
                return Wrap(ParseFunction(false));
            case "effect":
                Advance();
                return Wrap(new EffectSyntax { Body = ParseBody(), Span = SpanFrom(current) });
            case "slot" when !IsOperator(next, ":") && !IsOperator(next, "<=>"):
                return ParseSlot();
            case "item" or "cell" when IsOperator(next, "(") && !next.HasSpaceBefore:
                return ParseTemplate();
            case "style" when IsStyleStart(next):
                Advance();
                return Wrap(ParseStyle(current, false));
            case "private":
                throw Fail("'private' is only allowed on top-level items", current, Diagnostic.MisplacedPrivate);
        }

        if (keywords.IsReserved(current.Text))
        {
            throw Fail($"{Describe(current)} cannot start a node item");
        }

        if (keywords.IsStateBlockName(current.Text) && next.Kind == SyntaxTokenKind.NewLine)
        {
            return ParseStateBlock();
        }

        if (IsOperator(next, ":"))
        {
            return ParseProperty();
        }

        if (IsOperator(next, "<=>"))
        {
            return ParseTwoWayBinding();
        }

        return ParseNodeLine(true);
    }

    private SlotSyntax ParseSlot()
    {
        SyntaxToken start = Advance();
        string? name = IsNameToken(Current) ? Advance().Text : null;

        if (!IsEndOfStatement())
        {
            throw Fail($"expected end of line after '{(name is null ? "slot" : "slot " + name)}' but found {Describe(Current)}", hint: SlotHint());
        }

        IReadOnlyList<NodeItemSyntax> items = BlockFollows() ? ParseNodeBlock().Items : [];
        return new() { Span = SpanFrom(start), Name = name, Items = items };
    }

    private string SlotHint()
        => Current.Text switch
        {
            "=>" => "fill a slot with an indented block below 'slot Name'",
            "." => "a slot name is a single name, such as 'slot Header'",
            _ => "a slot is 'slot' or 'slot Name' alone on its line, with the name written bare",
        };

    private NodeStatementSyntax Wrap(StatementSyntax statement)
        => new() { Span = statement.Span, Statement = statement };

    private PropertyItemSyntax ParseProperty()
    {
        SyntaxToken name = ExpectName("a property name");
        ExpectOperator(":", "':' after the property name");
        return new() { Name = name.Text, Value = ParseExpression(), Span = SpanFrom(name) };
    }

    private TwoWayBindingSyntax ParseTwoWayBinding()
    {
        SyntaxToken name = Advance();
        Advance();
        SyntaxToken start = Current;
        ExpressionSyntax target = ParsePostfix();

        if (!IsAssignable(target))
        {
            throw Fail("the target of <=> must be assignable (a state, variable, or a member or index)", start);
        }

        return new() { Span = SpanFrom(name), Name = name.Text, Target = target };
    }

    private ShortcutSyntax ParseShortcut()
    {
        SyntaxToken start = Advance();
        ExpressionSyntax key = ParseHeaderExpression();
        ExpressionSyntax? modifiers = null;

        if (IsName("with"))
        {
            Advance();
            modifiers = ParseHeaderExpression();
        }

        return new() { Key = key, Modifiers = modifiers, Body = ParseBody(), Span = SpanFrom(start) };
    }

    private StateBlockSyntax ParseStateBlock()
    {
        SyntaxToken name = Advance();
        ParsedBlock<PropertyItemSyntax> block = ParseBlock(ParseProperty, "propertyBlock");
        return new() { Span = SpanFrom(name), State = Enum.Parse<VisualState>(name.Text), Properties = block.Items };
    }

    private TemplateSyntax ParseTemplate()
    {
        SyntaxToken keyword = Advance();
        IReadOnlyList<ParameterSyntax> parameters = ParseParameters();
        NodeBlockSyntax block = ParseNodeBlock();
        return new()
        {
            Span = SpanFrom(keyword),
            Kind = keyword.Text == "item" ? TemplateKind.Item : TemplateKind.Cell,
            Parameters = parameters,
            Block = block,
        };
    }

    private NodeBlockSyntax ParseNodeBlock()
    {
        ParsedBlock<NodeItemSyntax> block = ParseBlock(ParseNodeItem, "nodeBlock");
        return new() { Span = block.Span, Items = block.Items };
    }

    private NodeElementSyntax ParseNodeLine(bool allowBody)
    {
        SyntaxToken name = ExpectName("a node name");

        if (name.Text == "slot")
        {
            throw Fail("a slot cannot be written on the line of a match arm", name, hint: "end the line with '=>' and write the slot in an indented block below it");
        }

        string qualified = ParseNodeName(name);
        IReadOnlyList<ArgumentSyntax> arguments = [];
        ArgumentForm form = ArgumentForm.None;

        if (IsOperator("(") && !Current.HasSpaceBefore)
        {
            arguments = ParseArguments(new NameExpressionSyntax { Span = SpanFrom(name), Name = qualified });
            form = ArgumentForm.Call;
        }
        else if (IsLiteralToken(Current))
        {
            LiteralSyntax literal = ParseLiteral();
            arguments = [new ArgumentSyntax { Span = literal.Span, Value = literal }];
            form = ArgumentForm.Literal;
        }
        else if (Current.Kind == SyntaxTokenKind.Name && !keywords.IsReserved(Current.Text))
        {
            ExpressionSyntax path = ParseNamePath();
            arguments = [new ArgumentSyntax { Span = path.Span, Value = path }];
            form = ArgumentForm.Path;
        }

        StatementSyntax? defaultEvent = null;

        if (allowBody && IsOperator("=>"))
        {
            Advance();

            if (IsEndOfStatement())
            {
                throw Fail("expected a statement after '=>' (the default event handler)");
            }

            inlineDepth++;
            defaultEvent = ParseStatement();
            inlineDepth--;
        }

        IReadOnlyList<NodeItemSyntax> items = allowBody && BlockFollows() ? ParseNodeBlock().Items : [];
        return new()
        {
            Span = SpanFrom(name),
            Name = qualified,
            Arguments = arguments,
            Form = form,
            DefaultEvent = defaultEvent,
            Items = items,
        };
    }

    private string ParseNodeName(SyntaxToken first)
    {
        string name = ParseQualifiedTail(first.Text);

        if (IsOperator("."))
        {
            throw Fail(
                $"expected end of line but found '.' after the node name '{name}'",
                hint: "the dots of a qualified node name touch both names (Kit.Card), and a computed argument is written in parentheses: Text(.Name)");
        }

        return name;
    }

    private ExpressionSyntax ParseNamePath()
    {
        SyntaxToken first = Advance();
        ExpressionSyntax path = new NameExpressionSyntax { Span = first.Span, Name = first.Text };

        while (IsOperator(".") && !Current.HasSpaceBefore)
        {
            Advance();
            SyntaxToken member = Current;

            if (member.Kind != SyntaxTokenKind.Name || keywords.IsReserved(member.Text) || member.HasSpaceBefore)
            {
                throw Fail($"expected a name after '.' in a name path but found {Describe(member)}", member);
            }

            Advance();
            path = new MemberExpressionSyntax { Span = SpanFrom(first), Target = path, Name = member.Text };
        }

        if (IsOperator("(") && !Current.HasSpaceBefore)
        {
            throw Fail("a name path argument cannot be called; use parentheses after the node name, e.g. Text(f(x))");
        }

        return path;
    }

    private NodeIfSyntax ParseNodeIf()
    {
        SyntaxToken start = Advance();
        List<NodeBranchSyntax> branches = [ParseNodeBranch(start)];
        NodeBlockSyntax? elseBlock = null;

        while (IsName("else"))
        {
            SyntaxToken elseToken = Advance();

            if (IsName("if"))
            {
                Advance();
                branches.Add(ParseNodeBranch(elseToken));
            }
            else
            {
                elseBlock = ParseNodeBlock();
                break;
            }
        }

        return new() { Span = SpanFrom(start), Branches = branches, ElseBlock = elseBlock };
    }

    private NodeBranchSyntax ParseNodeBranch(SyntaxToken start)
    {
        ExpressionSyntax condition = ParseExpression();
        return new() { Condition = condition, Block = ParseNodeBlock(), Span = SpanFrom(start) };
    }

    private NodeForSyntax ParseNodeFor()
    {
        SyntaxToken start = Advance();
        PatternSyntax pattern = ParsePattern(true);
        ExpectKeyword("in");
        ExpressionSyntax iterable = ParseExpression();
        ExpressionSyntax? key = null;

        if (IsName("key"))
        {
            Advance();
            key = ParseExpression();
        }

        return new() { Span = SpanFrom(start), Pattern = pattern, Iterable = iterable, Key = key, Block = ParseNodeBlock() };
    }

    private NodeMatchSyntax ParseNodeMatch()
    {
        SyntaxToken start = Advance();
        ExpressionSyntax subject = ParseExpression();
        ParsedBlock<NodeMatchArmSyntax> arms = ParseBlock(ParseNodeMatchArm, "arms");
        return new() { Span = SpanFrom(start), Subject = subject, Arms = arms.Items };
    }

    private NodeMatchArmSyntax ParseNodeMatchArm()
    {
        SyntaxToken start = Current;
        PatternSyntax pattern = ParsePatternAlternatives();
        ExpressionSyntax? guard = ParseGuard();
        ExpectOperator("=>", "'=>' after the match pattern");

        if (Current.Kind == SyntaxTokenKind.NewLine)
        {
            return new() { Span = SpanFrom(start), Pattern = pattern, Guard = guard, Block = ParseNodeBlock() };
        }

        SyntaxToken lineStart = Current;
        NodeElementSyntax element = ParseNodeLine(false);
        return new()
        {
            Span = SpanFrom(start),
            Pattern = pattern,
            Guard = guard,
            Block = new() { Span = SpanFrom(lineStart), Items = [element] },
        };
    }
}
