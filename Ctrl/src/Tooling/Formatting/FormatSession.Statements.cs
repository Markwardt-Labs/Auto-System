namespace Markwardt.ControlScript;

internal sealed partial class FormatSession
{
    private Doc Text(string text)
        => docs.Text(text);

    private Doc Cat(params IEnumerable<Doc> parts)
        => docs.Concat(parts);

    private Doc Prefix(bool isPrivate)
        => docs.Text(isPrivate ? "private " : string.Empty);

    private void EmitStatements(IReadOnlyList<StatementSyntax> statements, int level)
    {
        foreach (StatementSyntax statement in statements)
        {
            EmitStatement(statement, level);
        }
    }

    private bool FitsInline(int level, Doc doc)
        => level * 2 + printer.PrintFlat(doc).Count(character => !char.IsLowSurrogate(character)) <= lineLimit;

    private void EmitWithBody(int level, Doc header, BodySyntax body, int offset, string blockSuffix = "")
    {
        if (NeedsVerbatim(offset))
        {
            Emit(level, Verbatim(offset, level), parsed.LogicalLineStart(offset), !body.IsInline);
            if (!body.IsInline)
            {
                EmitStatements(body.Statements, level + 1);
            }

            return;
        }

        if (body.IsInline && body.Statements.Count == 1 && SimpleDoc(body.Statements[0]) is { } inline)
        {
            Doc combined = Cat(header, Text(" => "), inline);
            if (FitsInline(level, combined))
            {
                EmitDoc(level, combined, offset);
                return;
            }
        }

        EmitDoc(level, Cat(header, Text(blockSuffix)), offset, true);
        EmitStatements(body.Statements, level + 1);
    }

    private Doc? SimpleDoc(StatementSyntax statement)
    {
        switch (statement)
        {
            case ExpressionStatementSyntax expression:
                return Expr(expression.Expression);
            case AssignmentSyntax { Value: not BlockExpressionSyntax } assignment:
                return Cat(Expr(assignment.Target), Text($" {AssignmentText(assignment.Operator)} "), Expr(assignment.Value));
            case ReturnStatementSyntax @return:
                return @return.Value is null ? Text("return") : Cat(Text("return "), Expr(@return.Value));
            case ThrowStatementSyntax @throw:
                return Cat(Text("throw "), Expr(@throw.Value));
            case BreakStatementSyntax:
                return Text("break");
            case ContinueStatementSyntax:
                return Text("continue");
            case IfStatementSyntax { IsInline: true } inline:
                return InlineIf(inline);
            case VariableDeclarationSyntax { Value: not BlockExpressionSyntax } variable:
                return Cat(DeclarationName(variable), Text(" = "), Expr(variable.Value));
            case DeriveDeclarationSyntax { Value: not BlockExpressionSyntax } derive:
                return Cat(Text($"{(derive.IsPrivate ? "private " : string.Empty)}derive {derive.Name} = "), Expr(derive.Value));
            default:
                return null;
        }
    }

    private Doc? InlineIf(IfStatementSyntax inline)
    {
        Doc? thenDoc = inline.Branches[0].Body.Statements.Count == 1 ? SimpleDoc(inline.Branches[0].Body.Statements[0]) : null;
        if (thenDoc is null)
        {
            return null;
        }

        List<Doc> parts = [Text("if "), Expr(inline.Branches[0].Condition), Text(" then "), thenDoc];
        if (inline.ElseBody is { } elseBody)
        {
            Doc? elseDoc = elseBody.Statements.Count == 1 ? SimpleDoc(elseBody.Statements[0]) : null;
            if (elseDoc is null)
            {
                return null;
            }

            parts.Add(Text(" else "));
            parts.Add(elseDoc);
        }

        return NoBreakStatement(Cat(parts), inline);
    }

    private Doc NoBreakStatement(Doc doc, SyntaxNode node)
        => NoBreak(doc, node);

    private string AssignmentText(AssignmentOperator op)
        => op switch
        {
            AssignmentOperator.Assign => "=",
            AssignmentOperator.AddAssign => "+=",
            AssignmentOperator.SubtractAssign => "-=",
            AssignmentOperator.MultiplyAssign => "*=",
            AssignmentOperator.DivideAssign => "/=",
            AssignmentOperator.RemainderAssign => "%=",
            AssignmentOperator.PowerAssign => "**=",
            _ => "??=",
        };

    private Doc DeclarationName(VariableDeclarationSyntax variable)
        => Cat(
            Text($"{(variable.IsPrivate ? "private " : string.Empty)}{(variable.IsConstant ? "constant" : "let")} "),
            PatternDoc(variable.Pattern),
            variable.Type is null ? Text(string.Empty) : Cat(Text(": "), TypeDoc(variable.Type)));

    private void EmitStatement(StatementSyntax statement, int level)
    {
        int offset = statement.Span.Start.Offset;
        switch (statement)
        {
            case FunctionDeclarationSyntax function:
                EmitFunction(function, level);
                break;
            case WindowSyntax window:
                EmitDoc(level, Cat(Prefix(window.IsPrivate), Text("window " + window.Name), window.Parameters.Count > 0 ? ParametersDoc(window.Parameters, offset) : Text(string.Empty), Text(window.IsHidden ? " hidden" : string.Empty)), offset, window.Items.Count > 0);
                EmitNodeItems(window.Items, level + 1);
                break;
            case ComponentSyntax component:
                EmitDoc(level, Cat(Prefix(component.IsPrivate), Text("component " + component.Name), component.Parameters.Count > 0 ? ParametersDoc(component.Parameters, offset) : Text(string.Empty)), offset, true);
                EmitNodeItems(component.Items, level + 1);
                break;
            case EnumerationSyntax enumeration:
                EmitEnumeration(enumeration, level);
                break;
            case RecordSyntax record:
                EmitRecord(record, level);
                break;
            case StyleSyntax style:
                EmitStyle(style, level);
                break;
            case ThemeSyntax theme:
                EmitTheme(theme, level);
                break;
            case TimerSyntax timer:
                EmitWithBody(level, Cat(Prefix(timer.IsPrivate), Text($"timer {timer.Name} {(timer.Mode == TimerMode.Every ? "every" : "after")} "), Expr(timer.Interval), Text(timer.IsPaused ? " paused" : string.Empty)), timer.Body, offset);
                break;
            case ServiceSyntax service:
                EmitWithBody(level, Cat(Prefix(service.IsPrivate), Text("service " + service.Name + (service.HasRestart ? " restart" : string.Empty)), service.RestartDelay is null ? Text(string.Empty) : Cat(Text(" "), Expr(service.RestartDelay))), service.Body, offset);
                break;
            case TraySyntax tray:
                EmitDoc(level, Cat(Prefix(tray.IsPrivate), Text("tray " + tray.Name)), offset, true);
                EmitNodeItems(tray.Items, level + 1);
                break;
            case TestSyntax test:
                EmitWithBody(level, Text("test " + test.Name), test.Body, offset);
                break;
            case HandlerSyntax handler:
                EmitWithBody(level, Cat(Text("on " + handler.EventName), handler.Parameters.Count > 0 ? ParametersDoc(handler.Parameters, offset) : Text(string.Empty)), handler.Body, offset);
                break;
            case ApplicationSyntax application:
                EmitDoc(level, Text("application"), offset, true);
                EmitNodeItems([.. application.Properties], level + 1);
                break;
            case ImportSyntax import:
                EmitImport(import, level);
                break;
            case EffectSyntax effect:
                EmitWithBody(level, Text("effect"), effect.Body, offset);
                break;
            case VariableDeclarationSyntax { Value: BlockExpressionSyntax block } variable:
                EmitDoc(level, Cat(DeclarationName(variable), Text(" =")), offset, true);
                EmitStatements(block.Statements, level + 1);
                break;
            case DeriveDeclarationSyntax { Value: BlockExpressionSyntax block } derive:
                EmitDoc(level, Text($"{(derive.IsPrivate ? "private " : string.Empty)}derive {derive.Name} ="), offset, true);
                EmitStatements(block.Statements, level + 1);
                break;
            case StateDeclarationSyntax state:
                EmitState(state, level);
                break;
            case AssignmentSyntax { Value: BlockExpressionSyntax block } assignment:
                EmitDoc(level, Cat(Expr(assignment.Target), Text($" {AssignmentText(assignment.Operator)}")), offset, true);
                EmitStatements(block.Statements, level + 1);
                break;
            case IfStatementSyntax ifStatement:
                EmitIf(ifStatement, level);
                break;
            case ForStatementSyntax forStatement:
                EmitBlockHeader(level, Cat(Text("for "), PatternDoc(forStatement.Pattern), Text(" in "), Expr(forStatement.Iterable)), forStatement.Body, offset);
                break;
            case WhileStatementSyntax whileStatement:
                EmitBlockHeader(level, Cat(Text("while "), Expr(whileStatement.Condition)), whileStatement.Body, offset);
                break;
            case MatchStatementSyntax match:
                EmitDoc(level, Cat(Text("match "), Expr(match.Subject)), offset, true);
                foreach (MatchArmSyntax arm in match.Arms)
                {
                    Doc head = Cat(PatternDoc(arm.Pattern), arm.Guard is null ? Text(string.Empty) : Cat(Text(" if "), Expr(arm.Guard)));
                    EmitWithBody(level + 1, head, arm.Body, arm.Span.Start.Offset, " =>");
                }

                break;
            case TryStatementSyntax @try:
                EmitTry(@try, level);
                break;
            default:
                Doc? simple = SimpleDoc(statement);
                EmitDoc(level, simple ?? Text(Slice(statement)), offset);
                break;
        }
    }

    private void EmitBlockHeader(int level, Doc header, BodySyntax body, int offset, bool allowBlank = true)
    {
        EmitDoc(level, header, offset, true, allowBlank);
        EmitStatements(body.Statements, level + 1);
    }

    private void EmitFunction(FunctionDeclarationSyntax function, int level)
    {
        int offset = function.Span.Start.Offset;
        int headerOffset = offset;
        foreach (AnnotationSyntax annotation in function.Annotations)
        {
            int annotationStart = annotation.Span.Start.Offset;
            Doc annotationDoc = annotation.Arguments.Count == 0
                ? Text("@" + annotation.Name)
                : Cat(Text("@" + annotation.Name), ArgumentsDoc(annotation.Arguments, parsed.FindToken(annotationStart, int.MaxValue, "(")?.Span.Start.Offset ?? annotationStart, parsed.LogicalLineEnd(annotationStart) - 1));
            EmitDoc(level, annotationDoc, annotationStart);
            int next = parsed.TokenIndexAtOrAfter(parsed.LogicalLineEnd(annotationStart));
            headerOffset = next < parsed.Tokens.Count ? parsed.Tokens[next].Span.Start.Offset : headerOffset;
        }

        Doc header = Cat(
            Prefix(function.IsPrivate),
            Text("function " + function.Name),
            ParametersDoc(function.Parameters, headerOffset),
            function.ReturnType is null ? Text(string.Empty) : Cat(Text(" -> "), TypeDoc(function.ReturnType)));
        EmitWithBody(level, header, function.Body, headerOffset);
    }

    private void EmitEnumeration(EnumerationSyntax enumeration, int level)
    {
        EmitDoc(level, Cat(Prefix(enumeration.IsPrivate), Text("enumeration " + enumeration.Name)), enumeration.Span.Start.Offset, true);
        foreach (EnumerationMemberSyntax member in enumeration.Members)
        {
            Emit(level + 1, member.Name + (member.Value is null ? string.Empty : " = " + Slice(member.Value)), member.Span.Start.Offset);
        }
    }

    private void EmitRecord(RecordSyntax record, int level)
    {
        EmitDoc(level, Cat(Prefix(record.IsPrivate), Text("record " + record.Name)), record.Span.Start.Offset, true);
        foreach (RecordFieldSyntax field in record.Fields)
        {
            Doc doc = Cat(
                Text(field.Name + ": "),
                TypeDoc(field.Type),
                Text(field.IsKey ? " key" : string.Empty),
                field.Default is null ? Text(string.Empty) : Cat(Text(" = "), Expr(field.Default)),
                Text(field.FormerName is null ? string.Empty : " formerly " + field.FormerName));
            EmitDoc(level + 1, doc, field.Span.Start.Offset);
        }
    }

    private void EmitStyle(StyleSyntax style, int level)
    {
        string name = style.Name is null ? string.Empty : " " + style.Name;
        string widget = style.ForWidget is null ? string.Empty : " for " + style.ForWidget;
        string bases = style.Extends.Count == 0 ? string.Empty : " extends " + string.Join(", ", style.Extends.Select(item => item.Name));
        EmitDoc(level, Cat(Prefix(style.IsPrivate), Text("style" + name + widget + bases)), style.Span.Start.Offset, style.Items.Count > 0);
        if (style.Items.Count == 0)
        {
            levelColumns[level + 1] = SourceIndent(style.Span.Start.Offset) + 1;
            lastLevel = level + 1;
        }

        EmitNodeItems(style.Items, level + 1);
    }

    private void EmitTheme(ThemeSyntax theme, int level)
    {
        EmitDoc(level, Cat(Prefix(theme.IsPrivate), Text("theme " + theme.Name + (theme.Extends is null ? string.Empty : " extends " + theme.Extends))), theme.Span.Start.Offset, true);
        foreach (SyntaxNode item in theme.Properties.Cast<SyntaxNode>().Concat(theme.Styles).OrderBy(node => node.Span.Start.Offset))
        {
            if (item is PropertyItemSyntax property)
            {
                EmitNodeItem(property, level + 1);
            }
            else
            {
                EmitStatement((StyleSyntax)item, level + 1);
            }
        }
    }

    private void EmitImport(ImportSyntax import, int level)
    {
        int offset = import.Span.Start.Offset;
        int end = parsed.LogicalLineEnd(offset);
        SyntaxToken? path = null;
        for (int index = parsed.TokenIndexAtOrAfter(offset); index < parsed.Tokens.Count && parsed.Tokens[index].Span.Start.Offset < end; index++)
        {
            if (parsed.Tokens[index].Kind is SyntaxTokenKind.String or SyntaxTokenKind.RawString)
            {
                path = parsed.Tokens[index];
                break;
            }
        }

        string pathText = path is null ? "\"\"" : parsed.Slice(path.Span.Start.Offset, path.Span.End.Offset);
        string text = import switch
        {
            { IsStyleRequest: true } => $"import styles from {pathText}",
            { Names.Count: > 0 } => $"import {string.Join(", ", import.Names.Select(name => name.Alias is null ? name.Name : $"{name.Name} as {name.Alias}"))} from {pathText}",
            _ => $"import {pathText}{(import.Alias is null ? string.Empty : " as " + import.Alias)}",
        };
        Emit(level, NeedsVerbatim(offset) ? Verbatim(offset, level) : text, parsed.LogicalLineStart(offset));
    }

    private void EmitState(StateDeclarationSyntax state, int level)
    {
        int offset = state.Span.Start.Offset;
        string suffix = string.Empty;
        if (state.Value is not BlockExpressionSyntax)
        {
            suffix += state.IsPersisted ? " persisted" : string.Empty;
            if (state.SharedKey is not null)
            {
                SyntaxToken? shared = parsed.FindToken(offset, parsed.LogicalLineEnd(offset), "shared");
                int keyIndex = shared is null ? -1 : parsed.TokenIndexAtOrAfter(shared.Span.End.Offset);
                suffix += " shared " + (keyIndex >= 0 && keyIndex < parsed.Tokens.Count ? parsed.Slice(parsed.Tokens[keyIndex].Span.Start.Offset, parsed.Tokens[keyIndex].Span.End.Offset) : "\"\"");
            }

            suffix += state.FormerName is null ? string.Empty : " formerly " + state.FormerName;
            suffix += state.IsSecret ? " secret" : string.Empty;
        }

        Doc head = Cat(Text($"{(state.IsPrivate ? "private " : string.Empty)}state {state.Name}"), state.Type is null ? Text(string.Empty) : Cat(Text(": "), TypeDoc(state.Type)), Text(" ="));
        if (state.Value is BlockExpressionSyntax block)
        {
            EmitDoc(level, head, offset, true);
            EmitStatements(block.Statements, level + 1);
            return;
        }

        EmitDoc(level, Cat(head, Text(" "), Expr(state.Value), Text(suffix)), offset);
    }

    private void EmitIf(IfStatementSyntax statement, int level)
    {
        int offset = statement.Span.Start.Offset;
        if (statement.IsInline)
        {
            EmitDoc(level, InlineIf(statement) ?? Text(Slice(statement)), offset);
            return;
        }

        for (int index = 0; index < statement.Branches.Count; index++)
        {
            IfBranchSyntax branch = statement.Branches[index];
            int headerOffset = offset;
            if (index > 0)
            {
                SyntaxToken? ifToken = parsed.PreviousToken(branch.Span.Start.Offset);
                SyntaxToken? elseToken = ifToken is null ? null : parsed.PreviousToken(ifToken.Span.Start.Offset);
                headerOffset = elseToken?.Span.Start.Offset ?? branch.Span.Start.Offset;
            }

            Doc header = Cat(Text(index == 0 ? "if " : "else if "), Expr(branch.Condition));
            EmitBlockHeader(level, header, branch.Body, headerOffset, index == 0);
        }

        if (statement.ElseBody is { } elseBody)
        {
            SyntaxToken? elseToken = elseBody.Statements.Count > 0 ? parsed.PreviousToken(LineStart(elseBody.Statements[0])) : null;
            EmitBlockHeader(level, Text("else"), elseBody, elseToken?.Span.Start.Offset ?? elseBody.Span.Start.Offset, false);
        }
    }

    private void EmitTry(TryStatementSyntax statement, int level)
    {
        EmitBlockHeader(level, Text("try"), statement.Body, statement.Span.Start.Offset);
        if (statement.Catch is { } catchClause)
        {
            EmitBlockHeader(level, Text("catch" + (catchClause.VariableName is null ? string.Empty : " " + catchClause.VariableName)), catchClause.Body, catchClause.Span.Start.Offset, false);
        }

        if (statement.Finally is { } finallyBody)
        {
            SyntaxToken? finallyToken = finallyBody.Statements.Count > 0 ? parsed.PreviousToken(LineStart(finallyBody.Statements[0])) : null;
            EmitBlockHeader(level, Text("finally"), finallyBody, finallyToken?.Span.Start.Offset ?? finallyBody.Span.Start.Offset, false);
        }
    }
}
