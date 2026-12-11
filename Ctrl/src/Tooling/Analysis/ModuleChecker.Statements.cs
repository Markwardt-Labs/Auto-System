namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly HashSet<SyntaxNode> hoisted = new(ReferenceEqualityComparer.Instance);
    private Symbol? currentFunction;
    private StaticType returnType = StaticType.Unknown;
    private int bindingDepth;
    private bool tailTainted;

    private void CheckTopLevel(IReadOnlyList<StatementSyntax> statements)
    {
        foreach (StatementSyntax statement in statements)
        {
            if (statement is VariableDeclarationSyntax or StateDeclarationSyntax or DeriveDeclarationSyntax)
            {
                hoisted.Add(statement);
            }
        }

        foreach (StatementSyntax statement in statements)
        {
            if (statement is VariableDeclarationSyntax or StateDeclarationSyntax or DeriveDeclarationSyntax)
            {
                VisitStatement(statement, StatementContext.TopLevel);
            }
        }

        foreach (StatementSyntax statement in statements)
        {
            if (statement is not (VariableDeclarationSyntax or StateDeclarationSyntax or DeriveDeclarationSyntax))
            {
                VisitStatement(statement, StatementContext.TopLevel);
            }
        }
    }

    private void VisitBlock(IReadOnlyList<StatementSyntax> statements, StatementContext context = StatementContext.Other, StaticType? tail = null)
    {
        foreach (FunctionDeclarationSyntax function in statements.OfType<FunctionDeclarationSyntax>())
        {
            if (hoisted.Add(function))
            {
                Symbol local = Declare(scope, function.Name, SymbolKind.Function, DeclarationNameSpan(function, function.Name), function);
                CreateParameterSymbols(function.Parameters, local);
                local.Type = ReturnTypeOf(function);
                ResolveParameterTypes(function.Parameters, local);
            }
        }

        bool ended = false;
        bool warned = false;
        for (int index = 0; index < statements.Count; index++)
        {
            StatementSyntax statement = statements[index];
            if (ended && !warned)
            {
                Warning(codes.Unreachable, "this code can never run", statement.Span, "the statement before it always leaves the block");
                warned = true;
            }

            VisitStatement(statement, context, index == statements.Count - 1 ? tail : null);
            ended |= statement is ReturnStatementSyntax or ThrowStatementSyntax or BreakStatementSyntax or ContinueStatementSyntax;
        }
    }

    private void VisitBody(BodySyntax body, StaticType? tail = null)
    {
        Push();
        VisitBlock(body.Statements, StatementContext.Other, tail);
        Pop();
    }

    private StaticType ReturnTypeOf(FunctionDeclarationSyntax function)
        => function.ReturnType is null ? StaticType.Unknown : TypeFromSyntax(function.ReturnType);

    private void VisitStatement(StatementSyntax statement, StatementContext context, StaticType? tail = null)
    {
        switch (statement)
        {
            case ImportSyntax:
                break;
            case ApplicationSyntax application:
                CheckApplication(application);
                break;
            case FunctionDeclarationSyntax function:
                CheckFunction(function);
                break;
            case WindowSyntax window:
                CheckWindow(window);
                break;
            case ComponentSyntax component:
                CheckComponent(component);
                break;
            case RecordSyntax record:
                CheckRecord(record);
                break;
            case EnumerationSyntax enumeration:
                CheckEnumeration(enumeration);
                break;
            case StyleSyntax style:
                CheckStyle(style);
                break;
            case ThemeSyntax theme:
                CheckTheme(theme);
                break;
            case TimerSyntax timer:
                Visit(timer.Interval);
                CheckCasingOf(timer.Name, DeclarationNameSpan(timer, timer.Name), true, "a timer");
                VisitBody(timer.Body);
                break;
            case ServiceSyntax service:
                CheckCasingOf(service.Name, DeclarationNameSpan(service, service.Name), true, "a service");
                if (service.RestartDelay is not null)
                {
                    Visit(service.RestartDelay);
                }

                VisitBody(service.Body);
                break;
            case TraySyntax tray:
                CheckCasingOf(tray.Name, DeclarationNameSpan(tray, tray.Name), true, "a tray");
                CheckTray(tray);
                break;
            case TestSyntax test:
                CheckCasingOf(test.Name, DeclarationNameSpan(test, test.Name), true, "a test");
                VisitBody(test.Body);
                break;
            case HandlerSyntax handler:
                CheckInstanceHandler(handler);
                break;
            case VariableDeclarationSyntax variable:
                VisitVariable(variable);
                break;
            case StateDeclarationSyntax state:
                VisitState(state, context);
                break;
            case DeriveDeclarationSyntax derive:
                VisitDerive(derive);
                break;
            case AssignmentSyntax assignment:
                VisitAssignment(assignment);
                break;
            case ExpressionStatementSyntax expression:
                ExprResult tailResult = Visit(expression.Expression, tail);
                if (tail is not null && tailResult.Tainted)
                {
                    tailTainted = true;
                }

                if (tail is { IsKnown: true })
                {
                    CheckAssignable(tail, tailResult.Type, expression.Expression, "the result");
                }

                break;
            case IfStatementSyntax ifStatement:
                VisitIf(ifStatement, tail);
                break;
            case ForStatementSyntax forStatement:
                VisitFor(forStatement);
                break;
            case WhileStatementSyntax whileStatement:
                Condition(whileStatement.Condition);
                VisitBody(whileStatement.Body);
                break;
            case MatchStatementSyntax match:
                VisitMatch(match, tail);
                break;
            case TryStatementSyntax tryStatement:
                VisitTry(tryStatement, tail);
                break;
            case ReturnStatementSyntax @return:
                if (@return.Value is not null)
                {
                    ExprResult value = Visit(@return.Value, returnType);
                    CheckAssignable(returnType, value.Type, @return.Value, "the returned value");
                    NoteReturn(value);
                }

                break;
            case ThrowStatementSyntax @throw:
                Visit(@throw.Value);
                break;
            case EffectSyntax effect:
                VisitBody(effect.Body);
                break;
        }
    }

    private void NoteReturn(ExprResult value)
    {
        if (currentFunction is not null && value.Tainted)
        {
            currentFunction.IsTainted = true;
        }
    }

    private void VisitVariable(VariableDeclarationSyntax variable)
    {
        StaticType declared = variable.Type is null ? StaticType.Unknown : TypeFromSyntax(variable.Type);
        ExprResult value = variable.Value is BlockExpressionSyntax block ? VisitBlockValue(block, declared) : Visit(variable.Value, declared);
        if (variable.Type is not null)
        {
            CheckAssignable(declared, value.Type, variable.Value, "the initial value");
        }

        StaticType type = variable.Type is not null ? declared : variable.IsConstant ? value.Type : value.Type.Widen();
        List<Symbol> symbols = BindPattern(variable.Pattern, hoisted.Contains(variable), variable.Type is null ? type : declared, SymbolKind.Value, variable.IsPrivate);
        foreach (Symbol symbol in symbols)
        {
            symbol.IsTainted |= value.Tainted;
            symbol.IsConstant = variable.IsConstant;
            CheckCasing(symbol, camel: true, "a value");
        }
    }

    private List<Symbol> BindPattern(PatternSyntax pattern, bool alreadyDeclared, StaticType type, SymbolKind kind, bool isPrivate = false)
    {
        List<Symbol> result = [];
        List<(string Name, SourceSpan Span, SyntaxNode Syntax)> names = [];
        CollectBindings(pattern, names);
        foreach ((string name, SourceSpan span, SyntaxNode syntax) in names)
        {
            Symbol? symbol = alreadyDeclared ? scope.Symbols.GetValueOrDefault(name) ?? moduleScope.Symbols.GetValueOrDefault(name) : Declare(scope, name, kind, span, syntax, isPrivate);
            if (symbol is null)
            {
                continue;
            }

            symbol.Type = pattern is BindingPatternSyntax ? type : StaticType.Unknown;
            result.Add(symbol);
        }

        return result;
    }

    private void CollectBindings(PatternSyntax pattern, List<(string Name, SourceSpan Span, SyntaxNode Syntax)> names)
    {
        switch (pattern)
        {
            case BindingPatternSyntax binding:
                names.Add((binding.Name, binding.Span, binding));
                break;
            case RestPatternSyntax rest:
                names.Add((rest.Name, TextSpan(rest.Span.Start.Offset + 3, rest.Name.Length), rest));
                break;
            case ListPatternSyntax list:
                foreach (PatternSyntax item in list.Items)
                {
                    CollectBindings(item, names);
                }

                break;
            case MapPatternSyntax map:
                CollectEntryBindings(map.Entries, names);
                break;
            case RecordPatternSyntax record:
                CollectEntryBindings(record.Entries, names);
                break;
            case AlternativesPatternSyntax alternatives when alternatives.Alternatives.Count > 0:
                CollectBindings(alternatives.Alternatives[0], names);
                break;
        }
    }

    private void CollectEntryBindings(IReadOnlyList<PatternEntrySyntax> entries, List<(string Name, SourceSpan Span, SyntaxNode Syntax)> names)
    {
        foreach (PatternEntrySyntax entry in entries)
        {
            if (entry.Pattern is null || entry.IsRest)
            {
                names.Add((entry.Name, TextSpan(entry.Span.Start.Offset + (entry.IsRest ? 3 : 0), entry.Name.Length), entry));
            }
            else
            {
                CollectBindings(entry.Pattern, names);
            }
        }
    }

    private ExprResult VisitBlockValue(BlockExpressionSyntax block, StaticType expected)
    {
        Push();
        VisitBlock(block.Statements, StatementContext.Other, expected.IsKnown ? expected : null);
        Pop();
        return ExprResult.Unknown;
    }

    private void VisitState(StateDeclarationSyntax state, StatementContext context)
    {
        SourceSpan nameSpan = DeclarationNameSpan(state, state.Name);
        if (context == StatementContext.Other)
        {
            Error(
                codes.MisplacedState,
                "a state can only be declared at the top level or directly in a window or component",
                state.Span,
                "declare it there, or use 'let' for a value that is local to this block");
        }

        if (state.IsPersisted && context != StatementContext.TopLevel)
        {
            List<DiagnosticFix> persistedFixes = [];
            SyntaxToken? persistedToken = parsed.FindToken(state.Span.Start.Offset, parsed.LogicalLineEnd(state.Span.Start.Offset), "persisted");
            if (persistedToken is not null && parsed.PreviousToken(persistedToken.Span.Start.Offset) is { } before)
            {
                persistedFixes.Add(Replace("remove 'persisted'", parsed.Span(before.Span.End.Offset, persistedToken.Span.End.Offset), string.Empty));
            }

            Error(codes.MisplacedPersisted, "'persisted' is only allowed on top-level states", state.Span, "move the state to the top level of the file, or remove 'persisted'", persistedFixes);
        }

        if (state.IsSecret && state.IsPersisted)
        {
            Error(codes.SecretPersisted, "a secret state cannot be persisted", state.Span, "persisted values are written to disk, which would expose the secret");
        }

        if (state.SharedKey is not null && (state.IsPersisted || state.IsSecret))
        {
            Error(codes.SharedConflict, $"a shared state cannot also be {(state.IsPersisted ? "persisted" : "secret")}", state.Span, "a shared value lives in the machine data store, where every script that uses the key can read it");
        }

        StaticType declared = state.Type is null ? StaticType.Unknown : TypeFromSyntax(state.Type);
        ExprResult value = state.Value is BlockExpressionSyntax block ? VisitBlockValue(block, declared) : Visit(state.Value, declared);
        if (state.Type is not null)
        {
            CheckAssignable(declared, value.Type, state.Value, "the initial value");
        }

        Symbol? symbol = hoisted.Contains(state) ? scope.Symbols.GetValueOrDefault(state.Name) ?? moduleScope.Symbols.GetValueOrDefault(state.Name) : Declare(scope, state.Name, SymbolKind.State, nameSpan, state, state.IsPrivate);
        if (symbol is null)
        {
            return;
        }

        symbol.Type = state.Type is not null ? declared : value.Type.Widen();
        symbol.IsTainted |= value.Tainted;
        CheckCasing(symbol, camel: true, "a state");
        if (state.SharedKey is not null)
        {
            Need("ReadStore", "a shared state", nameSpan);
        }
    }

    private void VisitDerive(DeriveDeclarationSyntax derive)
    {
        bindingDepth++;
        ExprResult value = derive.Value is BlockExpressionSyntax block ? VisitBlockValue(block, StaticType.Unknown) : Visit(derive.Value);
        bindingDepth--;
        Symbol? symbol = hoisted.Contains(derive) ? scope.Symbols.GetValueOrDefault(derive.Name) ?? moduleScope.Symbols.GetValueOrDefault(derive.Name) : Declare(scope, derive.Name, SymbolKind.Derive, DeclarationNameSpan(derive, derive.Name), derive, derive.IsPrivate);
        if (symbol is null)
        {
            return;
        }

        symbol.Type = value.Type;
        symbol.IsTainted |= value.Tainted;
        CheckCasing(symbol, camel: true, "a derived value");
    }

    private void VisitAssignment(AssignmentSyntax assignment)
    {
        if (bindingDepth > 0)
        {
            Error(codes.ImpureBinding, "a binding must not assign", assignment.Span, "bindings are re-evaluated whenever their inputs change, so they must be free of side effects; do the assignment in a handler or an effect");
        }

        StaticType expected = StaticType.Unknown;
        Symbol? root = null;
        switch (assignment.Target)
        {
            case NameExpressionSyntax name:
                ExprResult targetResult = ResolveName(name.Name, name.Span, ReferenceKind.Write);
                root = targetResult.Symbol?.Resolved;
                expected = targetResult.Type;
                if (root is { Kind: SymbolKind.Derive } or { Kind: SymbolKind.Value, IsConstant: true })
                {
                    Error(codes.ConstantAssignment, $"'{name.Name}' is {(root.Kind == SymbolKind.Derive ? "a derived value" : "a constant")} and cannot be assigned", name.Span, root.Kind == SymbolKind.Derive ? "a derived value is computed from other values" : "declare it with 'let' to assign it later");
                }

                if (root is { Kind: SymbolKind.State } || (root is { Kind: SymbolKind.Value } && root.Module == module.Path && moduleScope.Symbols.ContainsValue(root)))
                {
                    NoteStateWrite(root);
                }

                break;
            default:
                ExprResult member = Visit(assignment.Target, null, true);
                expected = member.Type;
                root = RootSymbol(assignment.Target);
                if (root is { Kind: SymbolKind.State })
                {
                    NoteStateWrite(root);
                }

                break;
        }

        ExprResult value = assignment.Value is BlockExpressionSyntax block ? VisitBlockValue(block, expected) : Visit(assignment.Value, expected);
        if (assignment.Operator == AssignmentOperator.Assign)
        {
            CheckAssignable(expected, value.Type, assignment.Value, "the assigned value");
        }
        else if (assignment.Operator == AssignmentOperator.AddAssign && expected.Kind == StaticTypeKind.Text && value.Type.IsKnown && value.Type.Kind != StaticTypeKind.Text)
        {
            CheckStringMix(assignment.Value, value.Type);
        }

        if (value.Tainted && root is not null)
        {
            root.IsTainted = true;
        }
    }

    private Symbol? RootSymbol(ExpressionSyntax expression)
    {
        ExpressionSyntax current = expression;
        while (true)
        {
            switch (current)
            {
                case MemberExpressionSyntax member:
                    current = member.Target;
                    break;
                case IndexExpressionSyntax index:
                    current = index.Target;
                    break;
                case NameExpressionSyntax name:
                    return scope.Lookup(name.Name)?.Resolved;
                default:
                    return null;
            }
        }
    }

    private void Condition(ExpressionSyntax condition)
    {
        ExprResult result = Visit(condition);
        CheckCondition(condition, result.Type);
    }

    private void CheckCondition(ExpressionSyntax condition, StaticType type)
    {
        if (!type.IsKnown || type.Kind == StaticTypeKind.Condition || type.Kind == StaticTypeKind.Null)
        {
            return;
        }

        if (type.Kind == StaticTypeKind.Union && type.Arguments.All(member => member.Kind is StaticTypeKind.Condition or StaticTypeKind.Null))
        {
            return;
        }

        string text = parsed.Slice(condition.Span.Start.Offset, parsed.End(condition));
        bool simple = condition is NameExpressionSyntax or MemberExpressionSyntax or IndexExpressionSyntax or CallExpressionSyntax;
        Error(
            codes.BadCondition,
            $"a condition must be a Condition or null, but this is {type.Describe()}",
            parsed.Extent(condition),
            simple ? $"test for presence with '{text} != null'" : "compare the value, for example with '!= null' or '== 0'",
            simple ? [Replace($"use '{text} != null'", parsed.Extent(condition), $"{text} != null")] : []);
    }

    private void VisitIf(IfStatementSyntax statement, StaticType? tail = null)
    {
        foreach (IfBranchSyntax branch in statement.Branches)
        {
            Condition(branch.Condition);
            VisitBody(branch.Body, tail);
        }

        if (statement.ElseBody is { } elseBody)
        {
            VisitBody(elseBody, tail);
        }
    }

    private void VisitFor(ForStatementSyntax statement)
    {
        ExprResult iterable = Visit(statement.Iterable);
        Push();
        StaticType element = ElementOf(iterable.Type);
        foreach (Symbol symbol in BindPattern(statement.Pattern, false, element, SymbolKind.Binding))
        {
            symbol.IsTainted |= iterable.Tainted;
            CheckCasing(symbol, camel: true, "a loop variable");
        }

        VisitPatternParts(statement.Pattern, element);
        VisitBlock(statement.Body.Statements);
        Pop();
    }

    private StaticType ElementOf(StaticType type)
        => type.Kind switch
        {
            StaticTypeKind.List => type.Element,
            StaticTypeKind.Range => StaticType.Integer,
            StaticTypeKind.Text => StaticType.Text,
            _ => StaticType.Unknown,
        };

    private void VisitTry(TryStatementSyntax statement, StaticType? tail = null)
    {
        VisitBody(statement.Body, tail);
        if (statement.Catch is { } catchClause)
        {
            Push();
            if (catchClause.VariableName is { } variable)
            {
                Symbol symbol = Declare(scope, variable, SymbolKind.Binding, NameSpan(catchClause.Span.Start.Offset, parsed.LogicalLineEnd(catchClause.Span.Start.Offset), variable), catchClause);
                symbol.Type = StaticType.Error;
                CheckCasing(symbol, camel: true, "the catch variable");
            }

            VisitBlock(catchClause.Body.Statements, StatementContext.Other, tail);
            Pop();
        }

        if (statement.Finally is { } finallyBody)
        {
            VisitBody(finallyBody);
        }
    }

    private void CheckFunction(FunctionDeclarationSyntax function)
    {
        Symbol? symbol = moduleScope.Symbols.GetValueOrDefault(function.Name) is { } top && ReferenceEquals(top.Syntax, function) ? top : scope.Symbols.GetValueOrDefault(function.Name);
        StaticType result = ReturnTypeOf(function);
        if (symbol is not null && ReferenceEquals(symbol.Syntax, function))
        {
            symbol.Type = result;
            CheckCasing(symbol, camel: false, "a function");
        }

        foreach (AnnotationSyntax annotation in function.Annotations)
        {
            CheckAnnotation(annotation);
        }

        Symbol? savedFunction = currentFunction;
        StaticType savedReturn = returnType;
        int savedBinding = bindingDepth;
        bool savedTail = tailTainted;
        tailTainted = false;
        currentFunction = symbol;
        returnType = function.Name == "Main" && result.Kind == StaticTypeKind.Integer ? StaticType.Union(result, StaticType.EnumerationOf("ExitCode")) : result;
        bindingDepth = 0;
        Push();
        DeclareParameters(function.Parameters, symbol);
        VisitBlock(function.Body.Statements, StatementContext.Other, returnType);
        CheckMissingReturn(function, result);
        Pop();
        if (tailTainted && symbol is not null)
        {
            symbol.IsTainted = true;
        }

        tailTainted = savedTail;
        currentFunction = savedFunction;
        returnType = savedReturn;
        bindingDepth = savedBinding;
        if (symbol is not null && services.TaintedFunctions is { } taints && symbol.IsTainted)
        {
            taints[function] = true;
        }
    }

    private void CheckAnnotation(AnnotationSyntax annotation)
    {
        string[] known = ["Exclusive", "Queued", "Debounced"];
        SourceSpan span = TextSpan(annotation.Span.Start.Offset + 1, annotation.Name.Length);
        if (!known.Contains(annotation.Name))
        {
            IReadOnlyList<string> near = known.Nearest(annotation.Name);
            Error(codes.UnknownMember, $"unknown annotation '@{annotation.Name}'", span, DidYouMean(near) ?? "the annotations are @Exclusive, @Queued and @Debounced(delay)", Suggest(near, span, annotation.Name));
            return;
        }

        foreach (ArgumentSyntax argument in annotation.Arguments)
        {
            Visit(argument.Value);
        }

        if (annotation.Name == "Debounced" && annotation.Arguments.Count != 1)
        {
            Error(codes.BadArguments, "@Debounced takes one argument, the delay", annotation.Span, "write @Debounced(300Milliseconds)");
        }
        else if (annotation.Name != "Debounced" && annotation.Arguments.Count > 0)
        {
            Error(codes.BadArguments, $"@{annotation.Name} takes no arguments", annotation.Span);
        }
    }

    private void CreateParameterSymbols(IReadOnlyList<ParameterSyntax> parameters, Symbol owner)
    {
        Scope parameterScope = new(null);
        foreach (ParameterSyntax parameter in parameters)
        {
            SourceSpan span = TextSpan(parameter.Span.Start.Offset + (parameter.IsRest ? 3 : 0), parameter.Name.Length);
            Declare(parameterScope, parameter.Name, SymbolKind.Parameter, span, parameter, parent: owner);
        }
    }

    private void ResolveParameterTypes(IReadOnlyList<ParameterSyntax> parameters, Symbol owner)
    {
        foreach (ParameterSyntax parameter in parameters)
        {
            if (owner.Members.GetValueOrDefault(parameter.Name) is not { } symbol)
            {
                continue;
            }

            StaticType type = parameter.Type is null ? StaticType.Unknown : TypeFromSyntax(parameter.Type);
            symbol.Type = parameter.IsRest && parameter.Type is null ? StaticType.ListOf(StaticType.Unknown) : type;
        }
    }

    private void DeclareParameters(IReadOnlyList<ParameterSyntax> parameters, Symbol? owner)
    {
        foreach (ParameterSyntax parameter in parameters)
        {
            SourceSpan span = TextSpan(parameter.Span.Start.Offset + (parameter.IsRest ? 3 : 0), parameter.Name.Length);
            Symbol symbol;
            if (owner?.Members.GetValueOrDefault(parameter.Name) is { } created && ReferenceEquals(created.Syntax, parameter))
            {
                symbol = created;
                scope.Symbols.TryAdd(parameter.Name, symbol);
            }
            else
            {
                symbol = Declare(scope, parameter.Name, SymbolKind.Parameter, span, parameter);
            }

            StaticType type = parameter.Type is null ? StaticType.Unknown : TypeFromSyntax(parameter.Type);
            if (parameter.IsRest && parameter.Type is null)
            {
                type = StaticType.ListOf(StaticType.Unknown);
            }

            symbol.Type = type;
            if (parameter.Default is not null)
            {
                ExprResult value = Visit(parameter.Default, type);
                if (parameter.Type is not null)
                {
                    CheckAssignable(type, value.Type, parameter.Default, "the default value");
                }
            }

            CheckCasing(symbol, camel: true, "a parameter");
        }
    }

    private void CheckMissingReturn(FunctionDeclarationSyntax function, StaticType result)
    {
        if (!result.IsKnown || result.IsNullable || function.Body.Statements.Count == 0 || YieldsValue(function.Body.Statements[^1]))
        {
            return;
        }

        Warning(
            codes.MissingReturn,
            $"'{function.Name}' declares the result {result.Describe()} but its last statement has no value, so it returns null",
            function.Body.Statements[^1].Span,
            "end the function with the value, or with 'return value'");
    }

    private bool YieldsValue(StatementSyntax statement)
        => statement switch
        {
            ExpressionStatementSyntax or ReturnStatementSyntax or ThrowStatementSyntax => true,
            IfStatementSyntax { ElseBody: { } elseBody } ifStatement => ifStatement.Branches.All(branch => branch.Body.Statements.Count > 0 && YieldsValue(branch.Body.Statements[^1])) && elseBody.Statements.Count > 0 && YieldsValue(elseBody.Statements[^1]),
            MatchStatementSyntax match => match.Arms.All(arm => arm.Body.Statements.Count > 0 && YieldsValue(arm.Body.Statements[^1])),
            TryStatementSyntax tryStatement => tryStatement.Body.Statements.Count > 0 && YieldsValue(tryStatement.Body.Statements[^1]) && (tryStatement.Catch is null || (tryStatement.Catch.Body.Statements.Count > 0 && YieldsValue(tryStatement.Catch.Body.Statements[^1]))),
            _ => false,
        };

    private void CheckInstanceHandler(HandlerSyntax handler)
    {
        SourceSpan span = TextSpan(handler.Span.Start.Offset + 2, handler.EventName.Length);
        span = NameSpan(handler.Span.Start.Offset, parsed.LogicalLineEnd(handler.Span.Start.Offset), handler.EventName);
        if (!widgets.InstanceEvents.Contains(handler.EventName))
        {
            IReadOnlyList<string> near = widgets.InstanceEvents.Nearest(handler.EventName);
            Error(codes.UnknownMember, $"unknown instance event '{handler.EventName}'", span, DidYouMean(near) ?? $"the instance events are {string.Join(", ", widgets.InstanceEvents)}", Suggest(near, span, handler.EventName));
        }

        Push();
        DeclareHandlerParameters(handler.Parameters);
        VisitBlock(handler.Body.Statements);
        Pop();
    }

    private void DeclareHandlerParameters(IReadOnlyList<ParameterSyntax> parameters)
    {
        foreach (ParameterSyntax parameter in parameters)
        {
            SourceSpan span = TextSpan(parameter.Span.Start.Offset + (parameter.IsRest ? 3 : 0), parameter.Name.Length);
            Symbol symbol = Declare(scope, parameter.Name, SymbolKind.Parameter, span, parameter);
            symbol.Type = parameter.Type is null ? StaticType.Unknown : TypeFromSyntax(parameter.Type);
            CheckCasing(symbol, camel: true, "a parameter");
        }
    }

    private void CheckRecord(RecordSyntax record)
    {
        Symbol? symbol = moduleScope.Symbols.GetValueOrDefault(record.Name);
        if (symbol is not null)
        {
            CheckCasing(symbol, camel: false, "a record");
        }

        foreach (RecordFieldSyntax field in record.Fields)
        {
            StaticType type = TypeFromSyntax(field.Type);
            if (symbol?.Members.GetValueOrDefault(field.Name) is { } fieldSymbol)
            {
                fieldSymbol.Type = type;
                CheckCasing(fieldSymbol, camel: false, "a record field");
            }

            if (field.Default is not null)
            {
                ExprResult value = Visit(field.Default, type);
                CheckAssignable(type, value.Type, field.Default, "the default value");
            }
        }
    }

    private void CheckEnumeration(EnumerationSyntax enumeration)
    {
        Symbol? symbol = moduleScope.Symbols.GetValueOrDefault(enumeration.Name);
        if (symbol is not null)
        {
            CheckCasing(symbol, camel: false, "an enumeration");
        }

        foreach (EnumerationMemberSyntax member in enumeration.Members)
        {
            if (symbol?.Members.GetValueOrDefault(member.Name) is { } memberSymbol)
            {
                memberSymbol.Type = StaticType.EnumerationOf(enumeration.Name);
                CheckCasing(memberSymbol, camel: false, "an enumeration member");
            }
        }
    }

    private void CheckApplication(ApplicationSyntax application)
    {
        foreach (PropertyItemSyntax property in application.Properties)
        {
            SourceSpan nameSpan = TextSpan(property.Span.Start.Offset, property.Name.Length);
            if (!widgets.ApplicationProperties.TryGetValue(property.Name, out string? type))
            {
                IReadOnlyList<string> near = widgets.ApplicationProperties.Keys.Nearest(property.Name);
                Error(codes.UnknownMember, $"unknown application property '{property.Name}'", nameSpan, DidYouMean(near), Suggest(near, nameSpan, property.Name));
                Visit(property.Value);
                continue;
            }

            Visit(property.Value, ExpectedFor(type, property.Name));
            if (property.Name == "Permissions" && property.Value is ListExpressionSyntax list)
            {
                module.DeclaredPermissions = [];
                module.PermissionListSpan = parsed.Extent(property.Value);
                foreach (ExpressionSyntax element in list.Elements)
                {
                    string? permission = element switch
                    {
                        EnumerationShorthandSyntax shorthand => shorthand.Name,
                        MemberExpressionSyntax { Target: NameExpressionSyntax { Name: "Permission" } } member => member.Name,
                        _ => null,
                    };
                    if (permission is not null)
                    {
                        module.DeclaredPermissions.Add(permission);
                    }
                }
            }
        }
    }
}
