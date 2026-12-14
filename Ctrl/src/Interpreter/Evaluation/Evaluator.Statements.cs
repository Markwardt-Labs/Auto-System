namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    private async ValueTask<Flow> ExecBody(BodySyntax body, IScriptScope parent, ExecutionFrame frame, ScriptType? expected)
        => await ExecBlock(body.Statements, parent.CreateChild(), frame, expected, true);

    private async ValueTask<Flow> ExecBlock(IReadOnlyList<StatementSyntax> statements, IScriptScope scope, ExecutionFrame frame, ScriptType? expected, bool hoist)
    {
        if (hoist)
        {
            foreach (StatementSyntax statement in statements)
            {
                if (statement is FunctionDeclarationSyntax declaration)
                {
                    scope.Declare(declaration.Name, new FunctionValue(CreateFunction(declaration, scope)), VariableKind.Definition);
                }
            }
        }

        Flow last = Flow.None;
        for (int index = 0; index < statements.Count; index++)
        {
            last = await Exec(statements[index], scope, frame, index == statements.Count - 1 ? expected : null);
            if (!last.IsNormal)
            {
                return last;
            }
        }

        return last;
    }

    private ValueTask<Flow> Exec(StatementSyntax statement, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        frame.Current = statement.Span;
        switch (statement)
        {
            case ExpressionStatementSyntax expression:
                return ExecExpression(expression, scope, frame, expected);
            case VariableDeclarationSyntax variable:
                return ExecVariable(variable, scope, frame);
            case AssignmentSyntax assignment:
                return ExecAssignment(assignment, scope, frame);
            case IfStatementSyntax conditional:
                return ExecIf(conditional, scope, frame, expected);
            case ForStatementSyntax loop:
                return ExecFor(loop, scope, frame);
            case WhileStatementSyntax loop:
                return ExecWhile(loop, scope, frame);
            case MatchStatementSyntax match:
                return ExecMatch(match, scope, frame, expected);
            case TryStatementSyntax attempt:
                return ExecTry(attempt, scope, frame, expected);
            case ReturnStatementSyntax result:
                return ExecReturn(result, scope, frame);
            case BreakStatementSyntax:
                return new(new Flow(FlowKind.Break, NullValue.Instance));
            case ContinueStatementSyntax:
                return new(new Flow(FlowKind.Continue, NullValue.Instance));
            case ThrowStatementSyntax thrown:
                return ExecThrow(thrown, scope, frame);
            case StateDeclarationSyntax state:
                return ExecState(state, scope, frame);
            case DeriveDeclarationSyntax derive:
                DeclareDerive(derive, scope);
                return new(Flow.None);
            case EffectSyntax effect:
                CreateEffect(effect, scope);
                return new(Flow.None);
            default:
                return new(Flow.None);
        }
    }

    private async ValueTask<Flow> ExecExpression(ExpressionStatementSyntax statement, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
        => Flow.Of(await Eval(statement.Expression, scope, frame, expected));

    private async ValueTask<Flow> ExecReturn(ReturnStatementSyntax statement, IScriptScope scope, ExecutionFrame frame)
        => new(FlowKind.Return, statement.Value is null ? NullValue.Instance : await Eval(statement.Value, scope, frame, frame.ReturnType));

    private async ValueTask<Flow> ExecThrow(ThrowStatementSyntax statement, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue thrown = await Eval(statement.Value, scope, frame);
        frame.Current = statement.Span;
        ScriptException exception = ScriptException.FromThrown(thrown);
        FillTrace(exception.Error, frame);
        throw exception;
    }

    private async ValueTask<Flow> ExecVariable(VariableDeclarationSyntax declaration, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptType? type = declaration.Type is null ? null : ResolveType(declaration.Type, scope);
        ScriptValue value = await Eval(declaration.Value, scope, frame, type);
        string label = declaration.Pattern is BindingPatternSyntax binding ? $"'{binding.Name}'" : "the declaration";
        if (type is not null)
        {
            value = CoerceTo(type, value, $"Annotation of {label}");
        }

        VariableKind kind = declaration.IsConstant ? VariableKind.Constant : VariableKind.Let;
        if (declaration.Pattern is BindingPatternSyntax name)
        {
            DeclareName(scope, name.Name, kind, type, value, declaration.IsPrivate);
            return Flow.None;
        }

        if (!await Bind(declaration.Pattern, value, scope, kind, frame.Cancellation))
        {
            throw ScriptException.ValueError($"The value {value.Describe()} does not match the pattern of the declaration");
        }

        return Flow.None;
    }

    private Variable DeclareName(IScriptScope scope, string name, VariableKind kind, ScriptType? type, ScriptValue value, bool isPrivate = false)
    {
        Variable? existing = scope.FindLocal(name);
        if (existing is { IsInitialized: false } && existing.Kind == kind)
        {
            existing.Type = type;
            existing.Initialize(value);
            return existing;
        }

        Variable variable = new(name, kind, type) { IsPrivate = isPrivate };
        variable.Initialize(value);
        return scope.Add(variable);
    }

    private async ValueTask<Flow> ExecState(StateDeclarationSyntax declaration, IScriptScope scope, ExecutionFrame frame)
    {
        await DeclareState(declaration, scope, frame.Cancellation);
        return Flow.None;
    }

    /// <inheritdoc />
    public async ValueTask<Variable> DeclareState(StateDeclarationSyntax declaration, IScriptScope scope, CancellationToken cancellation = default)
    {
        ScriptType? type = declaration.Type is null ? null : ResolveType(declaration.Type, scope);
        IStateCell cell = TakeEarlierState(declaration, scope, type) ?? await CreateState(declaration, scope, type, cancellation);

        Variable? existing = scope.FindLocal(declaration.Name);
        Variable variable;
        if (existing is { IsInitialized: false, Kind: VariableKind.State })
        {
            variable = existing;
            variable.Type = type;
        }
        else
        {
            variable = scope.Add(new Variable(declaration.Name, VariableKind.State, type) { IsPrivate = declaration.IsPrivate });
        }

        variable.Attach(cell);
        if (declaration.IsSecret)
        {
            variable.IsSecret = true;
            secrets.Track(variable);
        }

        return variable;
    }

    private IStateCell? TakeEarlierState(StateDeclarationSyntax declaration, IScriptScope scope, ScriptType? type)
    {
        IStateCell? earlier = handoff?.Take(declaration, scope);
        if (earlier is null)
        {
            return null;
        }

        ScriptValue held = reactive.Untrack(() => earlier.Value);
        ScriptValue value = handoff!.Upgrade(held);
        try
        {
            if (type is not null)
            {
                value = type.FromExternal(value);
            }
        }
        catch (ScriptException exception)
        {
            handoff!.Reset(declaration, scope, exception.Message);
            return null;
        }

        // A converted value goes into a cell of its own: what still shows the earlier program watches the earlier cell, and does not know the new types.
        return earlier.Name == declaration.Name && ReferenceEquals(value, held) ? earlier : CreateCell(declaration, value);
    }

    private IStateCell CreateCell(StateDeclarationSyntax declaration, ScriptValue value)
        => IsStored(declaration)
            ? CreateStoredCell(declaration, KeyOf(declaration), value)
            : reactive.CreateState(declaration.Name, value);

    private bool IsStored(StateDeclarationSyntax declaration)
        => stateStore is not null && reactive is IReactiveGraph && (declaration.IsPersisted || declaration.SharedKey is not null);

    private StateKey KeyOf(StateDeclarationSyntax declaration)
        => new() { Kind = declaration.SharedKey is null ? StateStorageKind.Persisted : StateStorageKind.Shared, Key = declaration.SharedKey ?? declaration.Name, FormerKey = declaration.FormerName };

    private IObservableStateCell CreateStoredCell(StateDeclarationSyntax declaration, StateKey key, ScriptValue value)
    {
        IObservableStateCell cell = ((IReactiveGraph)reactive).CreateObservableState(declaration.Name, value);
        cell.Changed += changed => _ = SaveState(key, changed.Value);
        SynchronizationContext? context = SynchronizationContext.Current;
        if (key.Kind == StateStorageKind.Shared && context is not null)
        {
            stateStore!.Watch(key, restored => context.Post(_ => cell.Restore(restored), null));
        }

        return cell;
    }

    private async ValueTask<IStateCell> CreateState(StateDeclarationSyntax declaration, IScriptScope scope, ScriptType? type, CancellationToken cancellation = default)
    {
        ScriptValue initial = await Evaluate(declaration.Value, scope, type, $"state {declaration.Name}", cancellation);
        if (type is not null)
        {
            initial = CoerceTo(type, initial, $"Annotation of state '{declaration.Name}'");
        }

        if (!IsStored(declaration))
        {
            return reactive.CreateState(declaration.Name, initial);
        }

        StateKey key = KeyOf(declaration);
        ScriptValue? saved = await stateStore!.Load(key, cancellation);
        if (saved is not null)
        {
            try
            {
                initial = type is null ? saved : type.FromExternal(saved);
            }
            catch (ScriptException exception)
            {
                await stateStore.Reject(key, saved, exception.Message, cancellation);
            }
        }
        else if (key.Kind == StateStorageKind.Shared)
        {
            await stateStore.Save(key, initial, cancellation);
        }

        return CreateStoredCell(declaration, key, initial);
    }

    private async Task SaveState(StateKey key, ScriptValue value)
    {
        try
        {
            await stateStore!.Save(key, value);
        }
        catch (ScriptException)
        {
        }
    }

    /// <inheritdoc />
    public Variable DeclareDerive(DeriveDeclarationSyntax declaration, IScriptScope scope)
    {
        IDerivedCell cell = reactive.CreateDerivedSlot(declaration.Name, () => EvaluateSlotSynchronously(declaration.Value, scope, null, $"derive {declaration.Name}"));
        Variable? existing = scope.FindLocal(declaration.Name);
        Variable variable = existing is { IsInitialized: false, Kind: VariableKind.Derive } ? existing : scope.Add(new Variable(declaration.Name, VariableKind.Derive) { IsPrivate = declaration.IsPrivate });
        variable.Attach(cell);
        return variable;
    }

    /// <inheritdoc />
    public IDisposable CreateEffect(EffectSyntax effect, IScriptScope scope, string? name = null)
    {
        ScriptFunction handler = CreateHandler(name is null ? "effect" : $"effect {name}", [], effect.Body, scope);
        return reactive.CreateEffect(name, async () => await Run(handler, []));
    }

    private async ValueTask<Flow> ExecIf(IfStatementSyntax statement, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        foreach (IfBranchSyntax branch in statement.Branches)
        {
            if (operations.IsTrue(await Eval(branch.Condition, scope, frame)))
            {
                return await ExecBody(branch.Body, scope, frame, expected);
            }
        }

        return statement.ElseBody is null ? Flow.None : await ExecBody(statement.ElseBody, scope, frame, expected);
    }

    private async ValueTask<Flow> RunLoopBody(BodySyntax body, IScriptScope iteration, ExecutionFrame frame)
    {
        try
        {
            return await ExecBlock(body.Statements, iteration, frame, null, true);
        }
        catch (FlowSignalException signal)
        {
            return signal.Flow;
        }
    }

    private async ValueTask<Flow> ExecWhile(WhileStatementSyntax loop, IScriptScope scope, ExecutionFrame frame)
    {
        while (operations.IsTrue(await Eval(loop.Condition, scope, frame)))
        {
            ThrowIfCancelled(frame);
            Flow flow = await RunLoopBody(loop.Body, scope.CreateChild(), frame);
            if (flow.Kind == FlowKind.Break)
            {
                break;
            }

            if (flow.Kind == FlowKind.Return)
            {
                return flow;
            }
        }

        return Flow.None;
    }

    private async ValueTask<Flow> ExecFor(ForStatementSyntax loop, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue iterable = await Eval(loop.Iterable, scope, frame);
        if (iterable is IScriptStream stream)
        {
            try
            {
                while (true)
                {
                    ThrowIfCancelled(frame);
                    ScriptValue? item = await stream.Next(frame.Cancellation);
                    if (item is null)
                    {
                        return Flow.None;
                    }

                    Flow flow = await RunIteration(loop, item, scope, frame);
                    if (flow.Kind == FlowKind.Break)
                    {
                        return Flow.None;
                    }

                    if (flow.Kind == FlowKind.Return)
                    {
                        return flow;
                    }
                }
            }
            finally
            {
                await stream.Close();
            }
        }

        foreach (ScriptValue item in operations.Iterate(iterable))
        {
            ThrowIfCancelled(frame);
            Flow flow = await RunIteration(loop, item, scope, frame);
            if (flow.Kind == FlowKind.Break)
            {
                break;
            }

            if (flow.Kind == FlowKind.Return)
            {
                return flow;
            }
        }

        return Flow.None;
    }

    private async ValueTask<Flow> RunIteration(ForStatementSyntax loop, ScriptValue item, IScriptScope scope, ExecutionFrame frame)
    {
        IScriptScope iteration = scope.CreateChild();
        if (loop.Pattern is BindingPatternSyntax binding)
        {
            iteration.Declare(binding.Name, item);
        }
        else if (!await Bind(loop.Pattern, item, iteration, VariableKind.Let, frame.Cancellation))
        {
            throw ScriptException.ValueError($"The item {item.Describe()} does not match the pattern of the for loop");
        }

        return await RunLoopBody(loop.Body, iteration, frame);
    }

    private async ValueTask<Flow> ExecMatch(MatchStatementSyntax match, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        ScriptValue subject = await Eval(match.Subject, scope, frame);
        foreach (MatchArmSyntax arm in match.Arms)
        {
            List<KeyValuePair<string, ScriptValue>> bindings = [];
            if (!await MatchPattern(arm.Pattern, subject, bindings, scope, frame, false))
            {
                continue;
            }

            IScriptScope armScope = scope.CreateChild();
            foreach (KeyValuePair<string, ScriptValue> binding in bindings)
            {
                armScope.Declare(binding.Key, binding.Value);
            }

            if (arm.Guard is not null && !operations.IsTrue(await Eval(arm.Guard, armScope, frame)))
            {
                continue;
            }

            frame.Current = arm.Span;
            return await ExecBody(arm.Body, armScope, frame, expected);
        }

        throw ScriptException.MatchError($"No match arm matched {subject.Describe()}", subject);
    }

    private ScriptException AsScriptException(Exception exception, ExecutionFrame frame)
    {
        ScriptException converted = exception as ScriptException ?? ScriptException.CancelledError("The task was cancelled");
        FillTrace(converted.Error, frame);
        return converted;
    }

    private async ValueTask<Flow> ExecTry(TryStatementSyntax statement, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        try
        {
            if (statement.Catch is null)
            {
                return await ExecBody(statement.Body, scope, frame, expected);
            }

            ScriptException caught;
            try
            {
                return await ExecBody(statement.Body, scope, frame, expected);
            }
            catch (ScriptException exception)
            {
                caught = AsScriptException(exception, frame);
            }
            catch (OperationCanceledException exception)
            {
                caught = AsScriptException(exception, frame);
            }

            IScriptScope catchScope = scope.CreateChild();
            if (statement.Catch.VariableName is not null)
            {
                catchScope.Declare(statement.Catch.VariableName, caught.Error);
            }

            return await ExecBody(statement.Catch.Body, catchScope, frame, expected);
        }
        finally
        {
            if (statement.Finally is not null)
            {
                await ExecBody(statement.Finally, scope, frame, null);
            }
        }
    }
}
