namespace Markwardt.ControlScript;

internal sealed partial class SyntaxParser
{
    private StatementSyntax ParseStatement()
    {
        SyntaxToken current = Current;

        if (current.IsOperator("@"))
        {
            return ParseFunction(false);
        }

        if (current.Kind == SyntaxTokenKind.Name)
        {
            switch (current.Text)
            {
                case "let" or "constant" or "state" or "derive":
                    return ParseDeclaration(current, false);
                case "if":
                    return ParseIf();
                case "for":
                    return ParseFor();
                case "while":
                    return ParseWhile();
                case "match":
                    return ParseMatch();
                case "try":
                    return ParseTry();
                case "return":
                    return ParseReturn();
                case "break":
                    Advance();
                    return new BreakStatementSyntax { Span = SpanFrom(current) };
                case "continue":
                    Advance();
                    return new ContinueStatementSyntax { Span = SpanFrom(current) };
                case "throw":
                    Advance();
                    return new ThrowStatementSyntax { Value = ParseExpression(), Span = SpanFrom(current) };
                case "effect":
                    Advance();
                    return new EffectSyntax { Body = ParseBody(), Span = SpanFrom(current) };
                case "function":
                    return ParseFunction(false);
                case "import":
                    throw Fail("'import' is only allowed at the top level of a file");
                case "private":
                    throw Fail("'private' is only allowed on top-level items", current, Diagnostic.MisplacedPrivate);
            }
        }

        return ParseExpressionOrAssignment();
    }

    private StatementSyntax ParseReturn()
    {
        SyntaxToken start = Advance();
        ExpressionSyntax? value = IsEndOfStatement() || IsName("else") ? null : ParseExpression();
        return new ReturnStatementSyntax { Span = SpanFrom(start), Value = value };
    }

    private StatementSyntax ParseExpressionOrAssignment()
    {
        SyntaxToken start = Current;
        ExpressionSyntax expression = ParseExpression();
        SyntaxToken current = Current;

        if (current.Kind == SyntaxTokenKind.Operator && ToAssignmentOperator(current.Text) is { } assignmentOperator)
        {
            if (!IsAssignable(expression))
            {
                throw Fail("invalid assignment target (a target is a variable, a member A.B or an index A[I])", start);
            }

            Advance();
            ExpressionSyntax value = ParseValue();
            return new AssignmentSyntax { Span = SpanFrom(start), Operator = assignmentOperator, Target = expression, Value = value };
        }

        return new ExpressionStatementSyntax { Span = SpanFrom(start), Expression = expression };
    }

    private AssignmentOperator? ToAssignmentOperator(string text)
        => text switch
        {
            "=" => AssignmentOperator.Assign,
            "+=" => AssignmentOperator.AddAssign,
            "-=" => AssignmentOperator.SubtractAssign,
            "*=" => AssignmentOperator.MultiplyAssign,
            "/=" => AssignmentOperator.DivideAssign,
            "%=" => AssignmentOperator.RemainderAssign,
            "**=" => AssignmentOperator.PowerAssign,
            "??=" => AssignmentOperator.CoalesceAssign,
            _ => null,
        };

    private bool IsAssignmentChain(ExpressionSyntax expression)
        => expression switch
        {
            NameExpressionSyntax or LiteralSyntax or GroupExpressionSyntax or ListExpressionSyntax or LambdaExpressionSyntax
                or ImplicitParameterSyntax or EnumerationShorthandSyntax => true,
            MemberExpressionSyntax member => IsAssignmentChain(member.Target),
            IndexExpressionSyntax { IsOptional: false } index => IsAssignmentChain(index.Target),
            SliceExpressionSyntax { IsOptional: false } slice => IsAssignmentChain(slice.Target),
            CallExpressionSyntax { IsOptional: false } call => IsAssignmentChain(call.Callee),
            _ => false,
        };

    private bool IsAssignable(ExpressionSyntax expression)
        => expression switch
        {
            NameExpressionSyntax => true,
            MemberExpressionSyntax { IsOptional: false } member => IsAssignmentChain(member.Target),
            IndexExpressionSyntax { IsOptional: false } index => IsAssignmentChain(index.Target),
            _ => false,
        };

    private ExpressionSyntax ParseValue()
    {
        if (Current.Kind != SyntaxTokenKind.NewLine)
        {
            return ParseExpression();
        }

        ParsedBlock<StatementSyntax> block = ParseBlock(ParseStatement);
        return new BlockExpressionSyntax { Span = block.Span, Statements = block.Items };
    }

    private StatementSyntax ParseDeclaration(SyntaxToken start, bool isPrivate)
    {
        SyntaxToken keyword = Advance();

        switch (keyword.Text)
        {
            case "let" or "constant":
                return ParseVariable(start, keyword, isPrivate);
            case "state":
                return ParseState(start, isPrivate);
            default:
                SyntaxToken name = ExpectName("a derived value name");
                ExpectOperator("=");
                return new DeriveDeclarationSyntax
                {
                    Span = SpanFrom(start),
                    Name = name.Text,
                    Value = ParseValue(),
                    IsPrivate = isPrivate,
                    Documentation = start.Documentation,
                };
        }
    }

    private VariableDeclarationSyntax ParseVariable(SyntaxToken start, SyntaxToken keyword, bool isPrivate)
    {
        PatternSyntax pattern = ParsePattern(true);
        TypeSyntax? type = null;

        if (IsOperator(":"))
        {
            Advance();
            type = ParseType();
            RejectArrowAfterType(type);
        }

        ExpectOperator("=");
        return new()
        {
            Span = SpanFrom(start),
            IsConstant = keyword.Text == "constant",
            Pattern = pattern,
            Type = type,
            Value = ParseValue(),
            IsPrivate = isPrivate,
            Documentation = start.Documentation,
        };
    }

    private StateDeclarationSyntax ParseState(SyntaxToken start, bool isPrivate)
    {
        SyntaxToken name = ExpectName("a state name");
        TypeSyntax? type = null;

        if (IsOperator(":"))
        {
            Advance();
            type = ParseType();
            RejectArrowAfterType(type);
        }

        ExpectOperator("=");
        bool isPersisted = false;
        bool isSecret = false;
        string? formerName = null;
        string? sharedKey = null;
        ExpressionSyntax value;

        if (Current.Kind == SyntaxTokenKind.NewLine)
        {
            value = ParseValue();
        }
        else
        {
            value = ParseExpression();

            while (true)
            {
                if (IsName("persisted") && !isPersisted)
                {
                    Advance();
                    isPersisted = true;
                }
                else if (IsName("shared") && sharedKey is null)
                {
                    Advance();
                    sharedKey = ParsePlainString("a string literal key after 'shared'", "a shared key must be a string literal (no interpolation) so tooling can list who uses which key");
                }
                else
                {
                    break;
                }
            }

            if (IsName("formerly"))
            {
                Advance();
                formerName = ExpectName("the old state name").Text;
            }

            if (IsName("secret"))
            {
                Advance();
                isSecret = true;
            }
        }

        return new()
        {
            Span = SpanFrom(start),
            Name = name.Text,
            Type = type,
            Value = value,
            IsPersisted = isPersisted,
            SharedKey = sharedKey,
            FormerName = formerName,
            IsSecret = isSecret,
            IsPrivate = isPrivate,
            Documentation = start.Documentation,
        };
    }

    private IfStatementSyntax ParseIf()
    {
        SyntaxToken start = Advance();
        SyntaxToken conditionStart = Current;
        ExpressionSyntax condition = ParseExpression();

        if (IsName("then"))
        {
            Advance();
            BodySyntax then = ParseInlineStatement();
            BodySyntax? elseBody = null;

            if (IsName("else"))
            {
                Advance();
                elseBody = ParseInlineStatement();
            }

            return new()
            {
                Span = SpanFrom(start),
                Branches = [new IfBranchSyntax { Span = then.Span, Condition = condition, Body = then }],
                ElseBody = elseBody,
                IsInline = true,
            };
        }

        List<IfBranchSyntax> branches = [new() { Span = SpanFrom(conditionStart), Condition = condition, Body = ParseBlockBody() }];
        BodySyntax? finalElse = null;

        while (IsName("else"))
        {
            Advance();

            if (IsName("if"))
            {
                Advance();
                SyntaxToken branchStart = Current;
                ExpressionSyntax branchCondition = ParseExpression();
                branches.Add(new() { Span = SpanFrom(branchStart), Condition = branchCondition, Body = ParseBlockBody() });
            }
            else
            {
                finalElse = ParseBlockBody();
                break;
            }
        }

        return new() { Span = SpanFrom(start), Branches = branches, ElseBody = finalElse };
    }

    private ForStatementSyntax ParseFor()
    {
        SyntaxToken start = Advance();
        PatternSyntax pattern = ParsePattern(true);
        ExpectKeyword("in");
        ExpressionSyntax iterable = ParseExpression();
        return new() { Span = SpanFrom(start), Pattern = pattern, Iterable = iterable, Body = ParseBlockBody() };
    }

    private WhileStatementSyntax ParseWhile()
    {
        SyntaxToken start = Advance();
        ExpressionSyntax condition = ParseExpression();
        return new() { Span = SpanFrom(start), Condition = condition, Body = ParseBlockBody() };
    }

    private TryStatementSyntax ParseTry()
    {
        SyntaxToken start = Advance();
        BodySyntax body = ParseBlockBody();
        CatchClauseSyntax? catchClause = null;
        BodySyntax? finallyBody = null;

        if (IsName("catch"))
        {
            SyntaxToken catchStart = Advance();
            string? variable = null;

            if (Current.Kind != SyntaxTokenKind.NewLine)
            {
                variable = ExpectName("the error variable name").Text;
            }

            catchClause = new() { VariableName = variable, Body = ParseBlockBody(), Span = SpanFrom(catchStart) };
        }

        if (IsName("finally"))
        {
            Advance();
            finallyBody = ParseBlockBody();
        }

        if (catchClause is null && finallyBody is null)
        {
            throw Fail("'try' needs a 'catch' or 'finally' block");
        }

        return new() { Span = SpanFrom(start), Body = body, Catch = catchClause, Finally = finallyBody };
    }

    private MatchStatementSyntax ParseMatch()
    {
        SyntaxToken start = Advance();
        ExpressionSyntax subject = ParseExpression();
        ParsedBlock<MatchArmSyntax> arms = ParseBlock(ParseMatchArm, "arms");
        return new() { Span = SpanFrom(start), Subject = subject, Arms = arms.Items };
    }

    private MatchArmSyntax ParseMatchArm()
    {
        SyntaxToken start = Current;
        PatternSyntax pattern = ParsePatternAlternatives();
        ExpressionSyntax? guard = ParseGuard();
        ExpectOperator("=>", "'=>' after the match pattern");
        BodySyntax body = Current.Kind == SyntaxTokenKind.NewLine ? ParseBlockBody() : ParseInlineStatement();
        return new() { Span = SpanFrom(start), Pattern = pattern, Guard = guard, Body = body };
    }

    private ExpressionSyntax? ParseGuard()
    {
        if (!IsName("if"))
        {
            return null;
        }

        Advance();
        return ParseHeaderExpression();
    }
}
