namespace Markwardt.ControlScript;

internal sealed partial class SyntaxParser
{
    private ExpressionSyntax ParseHeaderExpression()
    {
        headerDepth++;
        ExpressionSyntax expression = ParseExpression();
        headerDepth--;
        return expression;
    }

    private ExpressionSyntax ParseExpression()
    {
        SyntaxToken start = Current;
        expressionStart = position;

        if (!IsName("if"))
        {
            return ParsePipeline();
        }

        Advance();
        ExpressionSyntax condition = ParseExpression();
        ExpectKeyword("then");
        ExpressionSyntax then = ParseExpression();
        ExpressionSyntax? elseValue = null;

        if (IsName("else"))
        {
            Advance();
            elseValue = ParseExpression();
        }

        return new InlineIfExpressionSyntax { Span = SpanFrom(start), Condition = condition, Then = then, Else = elseValue };
    }

    private ExpressionSyntax ParsePipeline()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseNullish();

        while (IsOperator("|>"))
        {
            Advance();
            left = Binary(start, BinaryOperator.Pipe, left, ParseNullish());
        }

        return left;
    }

    private ExpressionSyntax ParseNullish()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseOr();

        while (IsOperator("??"))
        {
            Advance();
            left = Binary(start, BinaryOperator.Coalesce, left, ParseOr());
        }

        return left;
    }

    private ExpressionSyntax ParseOr()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseAnd();

        while (IsOperator("||"))
        {
            Advance();
            left = Binary(start, BinaryOperator.Or, left, ParseAnd());
        }

        return left;
    }

    private ExpressionSyntax ParseAnd()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseEquality();

        while (IsOperator("&&"))
        {
            Advance();
            left = Binary(start, BinaryOperator.And, left, ParseEquality());
        }

        return left;
    }

    private ExpressionSyntax ParseEquality()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseRelational();

        while (IsOperator("==") || IsOperator("!="))
        {
            BinaryOperator op = Advance().Text == "==" ? BinaryOperator.Equal : BinaryOperator.NotEqual;
            left = Binary(start, op, left, ParseRelational());
        }

        return left;
    }

    private ExpressionSyntax ParseRelational()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseRange();

        while (true)
        {
            SyntaxToken current = Current;
            bool isOperator = current.Kind == SyntaxTokenKind.Operator && current.Text is "<" or "<=" or ">" or ">=";
            bool isWord = current.Kind == SyntaxTokenKind.Name && current.Text is "in" or "is";

            if (!isOperator && !isWord)
            {
                return left;
            }

            Advance();

            if (current.Text == "is")
            {
                left = new IsExpressionSyntax { Span = SpanFrom(start), Operand = left, Type = ParseType() };
                continue;
            }

            BinaryOperator op = current.Text switch
            {
                "<" => BinaryOperator.Less,
                "<=" => BinaryOperator.LessOrEqual,
                ">" => BinaryOperator.Greater,
                ">=" => BinaryOperator.GreaterOrEqual,
                _ => BinaryOperator.In,
            };
            left = Binary(start, op, left, ParseRange());
        }
    }

    private ExpressionSyntax ParseRange()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseAdditive();

        if (!(IsOperator("..") || IsOperator("..=")))
        {
            return left;
        }

        bool inclusive = Advance().Text == "..=";

        if (openEnd && IsOperator("]"))
        {
            return new RangeExpressionSyntax { Span = SpanFrom(start), Start = left, IsInclusive = inclusive };
        }

        return new RangeExpressionSyntax { Span = SpanFrom(start), Start = left, End = ParseAdditive(), IsInclusive = inclusive };
    }

    private ExpressionSyntax ParseAdditive()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseMultiplicative();

        while (IsOperator("+") || IsOperator("-"))
        {
            BinaryOperator op = Advance().Text == "+" ? BinaryOperator.Add : BinaryOperator.Subtract;
            left = Binary(start, op, left, ParseMultiplicative());
        }

        return left;
    }

    private ExpressionSyntax ParseMultiplicative()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParseUnary();

        while (IsOperator("*") || IsOperator("/") || IsOperator("%"))
        {
            BinaryOperator op = Advance().Text switch
            {
                "*" => BinaryOperator.Multiply,
                "/" => BinaryOperator.Divide,
                _ => BinaryOperator.Remainder,
            };
            left = Binary(start, op, left, ParseUnary());
        }

        return left;
    }

    private ExpressionSyntax ParseUnary()
    {
        SyntaxToken current = Current;

        if (current.Kind == SyntaxTokenKind.Operator && current.Text is "-" or "!")
        {
            Advance();
            ExpressionSyntax operand = ParseUnary();
            return new UnaryExpressionSyntax
            {
                Span = SpanFrom(current),
                Operator = current.Text == "-" ? UnaryOperator.Negate : UnaryOperator.Not,
                Operand = operand,
            };
        }

        return ParsePower();
    }

    private ExpressionSyntax ParsePower()
    {
        SyntaxToken start = Current;
        ExpressionSyntax left = ParsePostfix();

        if (!IsOperator("**"))
        {
            return left;
        }

        Advance();
        return Binary(start, BinaryOperator.Power, left, ParseUnary());
    }

    private BinaryExpressionSyntax Binary(SyntaxToken start, BinaryOperator op, ExpressionSyntax left, ExpressionSyntax right)
        => new() { Span = SpanFrom(start), Operator = op, Left = left, Right = right };

    private ExpressionSyntax ParsePostfix()
    {
        SyntaxToken start = Current;
        ExpressionSyntax expression = ParsePrimary();

        while (true)
        {
            SyntaxToken current = Current;

            if (current.Kind != SyntaxTokenKind.Operator)
            {
                return expression;
            }

            switch (current.Text)
            {
                case ".":
                    Advance();
                    expression = new MemberExpressionSyntax { Span = SpanFrom(start), Target = expression, Name = ExpectMemberName("."), IsOptional = false };
                    break;
                case "?.":
                    Advance();

                    if (IsOperator("(") && !Current.HasSpaceBefore)
                    {
                        expression = new CallExpressionSyntax { Callee = expression, Arguments = ParseArguments(expression), IsOptional = true, Span = SpanFrom(start) };
                        break;
                    }

                    expression = new MemberExpressionSyntax { Span = SpanFrom(start), Target = expression, Name = ExpectMemberName("?."), IsOptional = true };
                    break;
                case "[" when !current.HasSpaceBefore:
                    Advance();
                    expression = ParseIndexer(start, expression, false);
                    break;
                case "?[":
                    Advance();
                    expression = ParseIndexer(start, expression, true);
                    break;
                case "(" when !current.HasSpaceBefore:
                    expression = new CallExpressionSyntax { Callee = expression, Arguments = ParseArguments(expression), Span = SpanFrom(start) };
                    break;
                default:
                    return expression;
            }
        }
    }

    private string ExpectMemberName(string after)
    {
        SyntaxToken member = Current;

        if (member.Kind != SyntaxTokenKind.Name)
        {
            throw Fail($"expected a member name after '{after}' but found {Describe(member)}");
        }

        Advance();
        return member.Text;
    }

    private ExpressionSyntax ParseIndexer(SyntaxToken start, ExpressionSyntax target, bool isOptional)
    {
        ParserContext saved = Enter(1);
        RangeExpressionSyntax? range = null;
        ExpressionSyntax? index = null;

        if (IsOperator("..") || IsOperator("..="))
        {
            SyntaxToken op = Advance();
            ExpressionSyntax? end = IsOperator("]") ? null : ParseExpression();
            range = new() { Span = SpanFrom(op), End = end, IsInclusive = op.Text == "..=" };
        }
        else
        {
            openEnd = true;
            ExpressionSyntax inner = ParseExpression();
            openEnd = false;

            if (inner is RangeExpressionSyntax parsedRange)
            {
                range = parsedRange;
            }
            else
            {
                index = inner;
            }
        }

        ExpectOperator("]", "']'");
        Leave(saved);
        return range is not null
            ? new SliceExpressionSyntax { Span = SpanFrom(start), Target = target, Range = range, IsOptional = isOptional }
            : new IndexExpressionSyntax { Span = SpanFrom(start), Target = target, Index = index!, IsOptional = isOptional };
    }

    private IReadOnlyList<ArgumentSyntax> ParseArguments(ExpressionSyntax? callee)
    {
        ExpectOperator("(");
        ParserContext saved = Enter(0);
        bool named = false;
        bool isMap = callee is NameExpressionSyntax { Name: "Map" };
        List<ArgumentSyntax> arguments = [];

        while (!IsOperator(")"))
        {
            arguments.Add(isMap ? ParseMapArgument() : ParseArgument(ref named));

            if (IsOperator(",") || Current.Kind == SyntaxTokenKind.NewLine)
            {
                Advance();
                continue;
            }

            break;
        }

        ExpectOperator(")", "')' or ',' in the argument list");
        Leave(saved);
        return arguments;
    }

    private ArgumentSyntax ParseMapArgument()
    {
        SyntaxToken current = Current;

        if (IsOperator("..."))
        {
            return ParseSpreadArgument();
        }

        if (current.Kind == SyntaxTokenKind.Name && IsOperator(Peek(), ":"))
        {
            Advance();
            Advance();
            return new() { Span = SpanFrom(current), Name = current.Text, Value = ParseExpression() };
        }

        SyntaxToken next = Peek();

        if (current.Kind == SyntaxTokenKind.Name && (IsOperator(next, ",") || IsOperator(next, ")") || next.Kind == SyntaxTokenKind.NewLine))
        {
            ExpressionSyntax value = ParseExpression();
            return new() { Span = value.Span, Name = current.Text, Value = value, IsShorthand = true };
        }

        throw Fail("in a Map(...) call a positional argument must be a bare name (shorthand for `name: name`); write `key: value` for any other entry");
    }

    private ArgumentSyntax ParseSpreadArgument()
    {
        SyntaxToken dots = Advance();
        ExpressionSyntax operand = ParseExpression();
        SourceSpan span = SpanFrom(dots);
        return new() { Span = span, Value = new SpreadSyntax { Span = span, Operand = operand } };
    }

    private ArgumentSyntax ParseArgument(ref bool named)
    {
        SyntaxToken current = Current;

        if (IsOperator("..."))
        {
            if (named)
            {
                throw Fail("a spread counts as a positional argument and cannot follow a named argument");
            }

            return ParseSpreadArgument();
        }

        if (current.Kind == SyntaxTokenKind.Name && IsOperator(Peek(), ":"))
        {
            Advance();
            Advance();
            named = true;
            return new() { Span = SpanFrom(current), Name = current.Text, Value = ParseExpression() };
        }

        if (named)
        {
            throw Fail("a positional argument cannot follow a named argument (positional arguments come first)");
        }

        ExpressionSyntax value = ParseExpression();
        return new() { Span = value.Span, Value = value };
    }

    private bool IsLiteralToken(SyntaxToken token)
        => token.Kind is SyntaxTokenKind.Integer or SyntaxTokenKind.Float or SyntaxTokenKind.Duration or SyntaxTokenKind.Percent
            or SyntaxTokenKind.Color or SyntaxTokenKind.String or SyntaxTokenKind.RawString or SyntaxTokenKind.Command
            || (token.Kind == SyntaxTokenKind.Name && token.Text is "true" or "false" or "null");

    private ExpressionSyntax ParsePrimary()
    {
        SyntaxToken current = Current;

        if (IsLiteralToken(current))
        {
            return ParseLiteral();
        }

        switch (current.Kind)
        {
            case SyntaxTokenKind.Name:
                return ParseNameOrLambda(current);
            case SyntaxTokenKind.Operator when current.Text == "(":
                return ParseGroupOrLambda(current);
            case SyntaxTokenKind.Operator when current.Text == "[":
                return ParseList(current);
            case SyntaxTokenKind.Operator when current.Text == ".":
                return ParseEnumerationShorthand(current);
        }

        throw Fail($"expected an expression but found {Describe(current)}");
    }

    private ExpressionSyntax ParseNameOrLambda(SyntaxToken current)
    {
        if (keywords.IsReserved(current.Text))
        {
            throw Fail($"expected an expression but found {Describe(current)}");
        }

        if (current.Text == "_")
        {
            if (IsOperator(Peek(), "=>"))
            {
                throw Fail("'_' is the implicit lambda parameter and cannot be named as a lambda parameter; write `Name => ...` or use `_` in the body", current);
            }

            Advance();
            return new ImplicitParameterSyntax { Span = current.Span };
        }

        if (headerDepth == 0 && position == expressionStart && IsOperator(Peek(), "=>"))
        {
            Advance();
            Advance();
            ParameterSyntax parameter = new() { Span = current.Span, Name = current.Text, Documentation = current.Documentation };
            ExpressionSyntax body = ParseExpression();
            return new LambdaExpressionSyntax { Span = SpanFrom(current), Parameters = [parameter], Body = body };
        }

        Advance();
        return new NameExpressionSyntax { Span = current.Span, Name = current.Text };
    }

    private ExpressionSyntax ParseEnumerationShorthand(SyntaxToken dot)
    {
        if (dot.IsFirstOnLine)
        {
            throw Fail("enumeration shorthand `.Name` never starts a line (a line that starts with '.' continues the previous line); use the qualified form `Type.Name`", dot);
        }

        Advance();
        SyntaxToken member = Current;

        if (member.Kind != SyntaxTokenKind.Name)
        {
            throw Fail($"expected an enumeration member name after '.' but found {Describe(member)}");
        }

        if (member.HasSpaceBefore)
        {
            throw Fail("the member name must directly follow the '.' of an enumeration shorthand", member);
        }

        Advance();
        return new EnumerationShorthandSyntax { Span = SpanFrom(dot), Name = member.Text };
    }

    private int FindMatchingClose(int open)
    {
        int depth = 0;

        for (int index = open; index < tokens.Count; index++)
        {
            SyntaxToken token = tokens[index];

            if (token.Kind != SyntaxTokenKind.Operator)
            {
                continue;
            }

            if (token.Text is "(" or "[" or "?[")
            {
                depth++;
            }
            else if (token.Text is ")" or "]")
            {
                depth--;

                if (depth == 0)
                {
                    return index;
                }
            }
        }

        return -1;
    }

    private ExpressionSyntax ParseGroupOrLambda(SyntaxToken open)
    {
        int index = position;
        int close = FindMatchingClose(index);

        if (close > 0)
        {
            int after = close + 1;

            if (newlineSkip > 0)
            {
                while (tokens[after].Kind == SyntaxTokenKind.NewLine)
                {
                    after++;
                }
            }

            if (headerDepth == 0 && index == expressionStart && tokens[after].IsOperator("=>"))
            {
                IReadOnlyList<ParameterSyntax> parameters = ParseParameters();
                ExpectOperator("=>");
                return new LambdaExpressionSyntax { Parameters = parameters, Body = ParseExpression(), Span = SpanFrom(open) };
            }
        }

        Advance();
        ParserContext saved = Enter(1);

        if (IsOperator(")"))
        {
            throw Fail("empty parentheses: '()' is only valid as an empty parameter list before '=>'");
        }

        ExpressionSyntax inner = ParseExpression();
        ExpectOperator(")", "')' to close the group");
        Leave(saved);
        return new GroupExpressionSyntax { Span = SpanFrom(open), Inner = inner };
    }

    private ExpressionSyntax ParseList(SyntaxToken open)
    {
        Advance();
        ParserContext saved = Enter(0);
        List<ExpressionSyntax> elements = [];

        while (!IsOperator("]"))
        {
            if (IsOperator("..."))
            {
                SyntaxToken dots = Advance();
                ExpressionSyntax operand = ParseExpression();
                elements.Add(new SpreadSyntax { Span = SpanFrom(dots), Operand = operand });
            }
            else
            {
                elements.Add(ParseExpression());
            }

            if (IsOperator(",") || Current.Kind == SyntaxTokenKind.NewLine)
            {
                Advance();
                continue;
            }

            break;
        }

        ExpectOperator("]", "']' or ',' in the list");
        Leave(saved);
        return new ListExpressionSyntax { Span = SpanFrom(open), Elements = elements };
    }
}
