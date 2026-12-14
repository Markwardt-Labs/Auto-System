namespace Markwardt.ControlScript;

/// <summary>
/// The evaluator: runs expressions, statements, handler bodies and functions of a program against a scope. Later layers (windows, timers, services, tests, the command line) use it to run their bodies in the environment a definition was declared in.
/// </summary>
internal interface IEvaluator
{
    /// <summary>
    /// Gets the call depth at which <c>StackError</c> is thrown.
    /// </summary>
    int MaximumCallDepth { get; }

    /// <summary>
    /// Evaluates an expression.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="scope">The scope it is evaluated in.</param>
    /// <param name="expected">The type the position expects, which resolves <c>.Member</c> shorthands and nothing else, or <see langword="null" />.</param>
    /// <param name="name">The name shown in stack traces.</param>
    /// <param name="cancellation">Cancels the evaluation.</param>
    /// <returns>The value.</returns>
    ValueTask<ScriptValue> Evaluate(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected = null, string name = "<expression>", CancellationToken cancellation = default);

    /// <summary>
    /// Evaluates an expression that must not suspend, as bindings and derived values do.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="scope">The scope it is evaluated in.</param>
    /// <param name="expected">The expected type, or <see langword="null" />.</param>
    /// <param name="name">The name shown in stack traces.</param>
    /// <param name="cancellation">Cancels the evaluation.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> when the evaluation suspends.</exception>
    ScriptValue EvaluateSynchronously(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected = null, string name = "<binding>", CancellationToken cancellation = default);

    /// <summary>
    /// Executes statements directly in a scope, so declarations land in that scope (a module's top level, a window body). Function declarations in the list are not hoisted.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="scope">The scope that receives the declarations.</param>
    /// <param name="name">The name shown in stack traces.</param>
    /// <param name="cancellation">Cancels the execution.</param>
    /// <returns>The value of the last statement.</returns>
    ValueTask<ScriptValue> Execute(IReadOnlyList<StatementSyntax> statements, IScriptScope scope, string name = "<statements>", CancellationToken cancellation = default);

    /// <summary>
    /// Runs a body (an event handler, a timer or service body, a test) in a new scope below the given one. <c>return</c> ends the body.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="scope">The scope the body closes over; parameters such as <c>event</c> are declared in it beforehand.</param>
    /// <param name="name">The name shown in stack traces.</param>
    /// <param name="cancellation">Cancels the run.</param>
    /// <returns>The value of the body.</returns>
    ValueTask<ScriptValue> Run(BodySyntax body, IScriptScope scope, string name = "<body>", CancellationToken cancellation = default);

    /// <summary>
    /// Calls a function value or constructs a record.
    /// </summary>
    /// <param name="callee">The function or record type.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The result.</returns>
    ValueTask<ScriptValue> Call(ScriptValue callee, CallArguments arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Creates the function of a declaration, with its annotations as behavior.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="scope">The scope it closes over.</param>
    /// <returns>The function.</returns>
    ScriptFunction CreateFunction(FunctionDeclarationSyntax declaration, IScriptScope scope);

    /// <summary>
    /// Creates a callable from a handler or template body, such as <c>on Click(event)</c>.
    /// </summary>
    /// <param name="name">The name shown in stack traces.</param>
    /// <param name="parameters">The parameters.</param>
    /// <param name="body">The body.</param>
    /// <param name="scope">The scope it closes over.</param>
    /// <returns>The function.</returns>
    ScriptFunction CreateHandler(string name, IReadOnlyList<ParameterSyntax> parameters, BodySyntax body, IScriptScope scope);

    /// <summary>
    /// Resolves an annotation.
    /// </summary>
    /// <param name="type">The annotation.</param>
    /// <param name="scope">The scope it is written in.</param>
    /// <returns>The type.</returns>
    ScriptType ResolveType(TypeSyntax type, IScriptScope scope);

    /// <summary>
    /// Evaluates a literal that needs no scope (numbers, plain strings, colors, durations, percents, booleans, null).
    /// </summary>
    /// <param name="literal">The literal.</param>
    /// <returns>The value.</returns>
    ScriptValue EvaluateLiteral(LiteralSyntax literal);

    /// <summary>
    /// Matches a value against a destructuring pattern and declares the names it binds in the scope.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="value">The value.</param>
    /// <param name="scope">The scope that receives the names.</param>
    /// <param name="kind">How the names are declared.</param>
    /// <param name="cancellation">Cancels the evaluation of the pattern's expressions.</param>
    /// <returns>Whether the value matched.</returns>
    ValueTask<bool> Bind(PatternSyntax pattern, ScriptValue value, IScriptScope scope, VariableKind kind = VariableKind.Let, CancellationToken cancellation = default);

    /// <summary>
    /// Declares a <c>state</c>: evaluates its initializer, checks the annotation, creates the cell through the reactive factory and binds the name.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="scope">The scope that receives the name.</param>
    /// <param name="cancellation">Cancels the evaluation.</param>
    /// <returns>The variable bound to the state.</returns>
    ValueTask<Variable> DeclareState(StateDeclarationSyntax declaration, IScriptScope scope, CancellationToken cancellation = default);

    /// <summary>
    /// Declares a <c>derive</c>: creates the derived cell and binds the name.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="scope">The scope that receives the name.</param>
    /// <returns>The variable bound to the derived value.</returns>
    Variable DeclareDerive(DeriveDeclarationSyntax declaration, IScriptScope scope);

    /// <summary>
    /// Creates an <c>effect</c> through the reactive factory.
    /// </summary>
    /// <param name="effect">The effect.</param>
    /// <param name="scope">The scope its body closes over.</param>
    /// <param name="name">The effect name, or <see langword="null" />.</param>
    /// <returns>The handle that stops the effect.</returns>
    IDisposable CreateEffect(EffectSyntax effect, IScriptScope scope, string? name = null);

    /// <summary>
    /// Gets the type to declare for an enumeration: during a hot reload, the running one when its members are the same.
    /// </summary>
    /// <param name="modulePath">The declaring file.</param>
    /// <param name="declared">The type just read from the source.</param>
    /// <returns>The type to use.</returns>
    EnumerationType KeepEnumeration(string modulePath, EnumerationType declared);

    /// <summary>
    /// Remembers the syntax and scope of a script record so its field defaults are evaluated asynchronously, in the scope of the declaration, each time a record is constructed.
    /// </summary>
    /// <param name="type">The record type.</param>
    /// <param name="syntax">The declaration.</param>
    /// <param name="scope">The declaring scope.</param>
    void RegisterRecord(RecordType type, RecordSyntax syntax, IScriptScope scope);

    /// <summary>
    /// Creates a function that evaluates an expression synchronously each time it is called (a record field default).
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="scope">The scope it is evaluated in.</param>
    /// <param name="expected">The expected type, or <see langword="null" />.</param>
    /// <returns>The thunk.</returns>
    Func<ScriptValue> CreateThunk(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected = null);
}

/// <summary>
/// The default evaluator, a tree walker over the syntax records.
/// </summary>
/// <param name="operations">The operators and value-level operations.</param>
/// <param name="registry">The built-in registry.</param>
/// <param name="reactive">Creates states, derived values and effects.</param>
/// <param name="callStack">Tracks the running frame across asynchronous calls.</param>
/// <param name="types">Resolves annotations.</param>
/// <param name="secrets">Masks secret states.</param>
/// <param name="stateStore">The storage behind <c>persisted</c> and <c>shared</c> states, or <see langword="null" />.</param>
/// <param name="handoff">The states of an earlier version to carry over, or <see langword="null" />.</param>
/// <param name="policies">Enforces <c>@Debounced</c>, or <see langword="null" /> to leave the annotation as metadata.</param>
/// <param name="interrupt">Ends code that cancellation cannot reach, or <see langword="null" />.</param>
internal sealed partial class Evaluator(IValueOperations operations, IBuiltinRegistry registry, IReactiveFactory reactive, ICallStack callStack, ITypeResolver types, ISecretMask secrets, IStateStore? stateStore = null, IStateHandoff? handoff = null, IFunctionPolicies? policies = null, IExecutionInterrupt? interrupt = null) : IEvaluator, IFunctionRunner
{
    private readonly int relayDepth = 64;
    private readonly InterruptFlag interrupted = interrupt?.Flag ?? new();
    private readonly IImplicitParameters implicits = new ImplicitParameters();
    private readonly ConcurrentDictionary<SyntaxNode, ParameterSyntax[]> implicitParameters = new(ReferenceEqualityComparer.Instance);
    private readonly ConcurrentDictionary<TypeSyntax, ScriptType> typeCache = new(ReferenceEqualityComparer.Instance);
    private readonly ConcurrentDictionary<RecordType, (RecordSyntax Syntax, IScriptScope Scope)> records = new(ReferenceEqualityComparer.Instance);
    private readonly ConditionalWeakTable<StatementSyntax, BodySyntax> modules = [];

    /// <inheritdoc />
    public int MaximumCallDepth => 10_000;

    private ExecutionFrame Enter(string name, ScriptType? returnType = null, CancellationToken cancellation = default)
    {
        if (interrupted.IsRaised)
        {
            throw Interrupted();
        }

        ExecutionFrame frame = new(name, callStack.Current, returnType, cancellation);
        if (frame.Depth > MaximumCallDepth)
        {
            throw ScriptException.StackError($"The call depth limit of {MaximumCallDepth} was exceeded in {name}");
        }

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw ScriptException.StackError($"The native stack is exhausted at call depth {frame.Depth} in {name}");
        }

        callStack.Current = frame;
        return frame;
    }

    private void FillTrace(ErrorValue error, ExecutionFrame frame)
    {
        if (error.StackTrace.Count > 0)
        {
            return;
        }

        for (ExecutionFrame? current = frame; current is not null; current = current.Parent)
        {
            error.StackTrace.Items.Add(new TextValue(current.Describe()));
        }
    }

    /// <summary>
    /// Records the script stack trace of an error where it first reaches a frame, and tells whether the frame is deep enough
    /// that the error has to leave it as a fresh exception (see <see cref="ScriptException.Relayed"/>).
    /// </summary>
    /// <param name="exception">The error.</param>
    /// <param name="frame">The frame it is leaving.</param>
    /// <returns>Whether to relay it.</returns>
    private bool Trace(ScriptException exception, ExecutionFrame frame)
    {
        FillTrace(exception.Error, frame);
        return frame.Depth > relayDepth;
    }

    private void ThrowIfCancelled(ExecutionFrame frame)
    {
        if (frame.Cancellation.IsCancellationRequested)
        {
            throw ScriptException.CancelledError("The task was cancelled");
        }

        if (interrupted.IsRaised)
        {
            throw Interrupted();
        }
    }

    private ScriptException Interrupted()
        => ScriptException.CancelledError("The script was interrupted because it ran without yielding while the instance was stopping");

    private ScriptValue CoerceTo(ScriptType type, ScriptValue value, string context)
    {
        try
        {
            return type.Coerce(value);
        }
        catch (ScriptException exception) when (exception.Error.Kind.Name == "TypeError")
        {
            throw ScriptException.TypeError($"{context}: {exception.Message}");
        }
    }

    /// <inheritdoc />
    public ValueTask<ScriptValue> Evaluate(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected = null, string name = "<expression>", CancellationToken cancellation = default)
    {
        if (Compiles)
        {
            ScriptFunction function = new(name, [], null, expression, null, scope, this, types, expression.Span) { ExpectedResult = expected };
            if (Code(function) is { } code)
            {
                return RunCompiled(function, code, [], cancellation);
            }
        }

        return EvaluateInterpreted(expression, scope, expected, name, cancellation);
    }

    private async ValueTask<ScriptValue> EvaluateInterpreted(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected, string name, CancellationToken cancellation)
    {
        ExecutionFrame? previous = callStack.Current;
        ExecutionFrame frame = Enter(name, cancellation: cancellation);
        try
        {
            return await Eval(expression, scope, frame, expected);
        }
        catch (ScriptException exception) when (Trace(exception, frame))
        {
            throw exception.Relayed();
        }
        finally
        {
            callStack.Current = previous;
        }
    }

    /// <inheritdoc />
    public ScriptValue EvaluateSynchronously(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected = null, string name = "<binding>", CancellationToken cancellation = default)
    {
        ExecutionFrame? previous = callStack.Current;
        try
        {
            return Evaluate(expression, scope, expected, name, cancellation).CompleteSynchronously();
        }
        finally
        {
            callStack.Current = previous;
        }
    }

    private Slot EvaluateSlotSynchronously(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected, string name)
    {
        if (!Compiles)
        {
            return Slot.From(EvaluateSynchronously(expression, scope, expected, name));
        }

        ExecutionFrame? previous = callStack.Current;
        try
        {
            ScriptFunction function = new(name, [], null, expression, null, scope, this, types, expression.Span) { ExpectedResult = expected };
            return Code(function) is { } code
                ? RunCompiled(function, code, null, default, default, 0, default).CompleteSynchronously()
                : Slot.From(EvaluateInterpreted(expression, scope, expected, name, default).CompleteSynchronously());
        }
        finally
        {
            callStack.Current = previous;
        }
    }

    /// <inheritdoc />
    public ValueTask<ScriptValue> Execute(IReadOnlyList<StatementSyntax> statements, IScriptScope scope, string name = "<statements>", CancellationToken cancellation = default)
    {
        if (Compiles && statements.Count > 0)
        {
            BodySyntax body = modules.GetValue(statements[0], first => new BodySyntax { Statements = statements, Span = first.Span });
            if (!ReferenceEquals(body.Statements, statements) && !body.Statements.SequenceEqual(statements, ReferenceEqualityComparer.Instance))
            {
                body = new BodySyntax { Statements = statements, Span = statements[0].Span };
            }

            ScriptFunction function = new(name, [], body, null, null, scope, this, types, body.Span) { IsModuleLevel = true };
            if (Code(function) is { } code)
            {
                return RunCompiled(function, code, [], cancellation);
            }
        }

        return ExecuteInterpreted(statements, scope, name, cancellation);
    }

    private async ValueTask<ScriptValue> ExecuteInterpreted(IReadOnlyList<StatementSyntax> statements, IScriptScope scope, string name, CancellationToken cancellation)
    {
        ExecutionFrame? previous = callStack.Current;
        ExecutionFrame frame = Enter(name, cancellation: cancellation);
        try
        {
            Flow flow = await ExecBlock(statements, scope, frame, null, false);
            return flow.Value;
        }
        catch (FlowSignalException signal)
        {
            return signal.Flow.Value;
        }
        catch (ScriptException exception) when (Trace(exception, frame))
        {
            throw exception.Relayed();
        }
        finally
        {
            callStack.Current = previous;
        }
    }

    /// <inheritdoc />
    public ValueTask<ScriptValue> Run(BodySyntax body, IScriptScope scope, string name = "<body>", CancellationToken cancellation = default)
    {
        if (Compiles)
        {
            ScriptFunction function = CreateHandler(name, [], body, scope);
            if (Code(function) is { } code)
            {
                return RunCompiled(function, code, [], cancellation);
            }
        }

        return RunInterpreted(body, scope, name, cancellation);
    }

    private async ValueTask<ScriptValue> RunInterpreted(BodySyntax body, IScriptScope scope, string name, CancellationToken cancellation)
    {
        ExecutionFrame? previous = callStack.Current;
        ExecutionFrame frame = Enter(name, cancellation: cancellation);
        try
        {
            Flow flow = await ExecBody(body, scope, frame, null);
            return flow.Value;
        }
        catch (FlowSignalException signal)
        {
            return signal.Flow.Value;
        }
        catch (ScriptException exception) when (Trace(exception, frame))
        {
            throw exception.Relayed();
        }
        finally
        {
            callStack.Current = previous;
        }
    }

    /// <inheritdoc />
    public ValueTask<ScriptValue> Call(ScriptValue callee, CallArguments arguments, CancellationToken cancellation = default)
        => callee is RecordType record ? CreateRecord(record, arguments, cancellation) : operations.Call(callee, arguments, cancellation);

    /// <inheritdoc />
    public ScriptFunction CreateFunction(FunctionDeclarationSyntax declaration, IScriptScope scope)
    {
        bool exclusive = false;
        bool queued = false;
        DurationValue? debounce = null;
        foreach (AnnotationSyntax annotation in declaration.Annotations)
        {
            switch (annotation.Name)
            {
                case "Exclusive":
                    exclusive = true;
                    break;
                case "Queued":
                    queued = true;
                    break;
                case "Debounced":
                    debounce = annotation.Arguments.Count > 0 && EvaluateSynchronously(annotation.Arguments[0].Value, scope, null, $"@Debounced on {declaration.Name}") is DurationValue delay
                        ? delay
                        : throw ScriptException.TypeError($"@Debounced on {declaration.Name} needs a Duration");
                    break;
            }
        }

        return new ScriptFunction(declaration.Name, declaration.Parameters, declaration.Body, null, declaration.ReturnType, scope, this, types, declaration.Span)
        {
            Documentation = declaration.Documentation,
            IsExclusive = exclusive,
            IsQueued = queued,
            DebounceDelay = debounce,
            Policies = policies,
        };
    }

    /// <inheritdoc />
    public ScriptFunction CreateHandler(string name, IReadOnlyList<ParameterSyntax> parameters, BodySyntax body, IScriptScope scope)
        => new(name, parameters, body, null, null, scope, this, types, body.Span);

    /// <inheritdoc />
    public ScriptType ResolveType(TypeSyntax type, IScriptScope scope)
        => typeCache.GetOrAdd(type, syntax => types.Resolve(syntax, scope));

    /// <inheritdoc />
    public EnumerationType KeepEnumeration(string modulePath, EnumerationType declared)
        => handoff?.Keep(modulePath, declared) ?? declared;

    /// <inheritdoc />
    public void RegisterRecord(RecordType type, RecordSyntax syntax, IScriptScope scope)
        => records[type] = (syntax, scope);

    /// <inheritdoc />
    public Func<ScriptValue> CreateThunk(ExpressionSyntax expression, IScriptScope scope, ScriptType? expected = null)
        => () => EvaluateSynchronously(expression, scope, expected, "<default>");

    /// <inheritdoc />
    public ValueTask<ScriptValue> Run(ScriptFunction function, ScriptValue?[] values, CancellationToken cancellation = default)
        => Code(function) is { } code ? RunCompiled(function, code, values, cancellation) : Interpret(function, values, cancellation);

    /// <inheritdoc />
    public ValueTask<Slot> Run(ScriptFunction function, Slot first, Slot second, int count, CancellationToken cancellation = default)
    {
        if (Code(function) is { } code)
        {
            return RunCompiled(function, code, null, first, second, count, cancellation);
        }

        ScriptValue?[] values = new ScriptValue?[function.Parameters.Count];
        if (count > 0)
        {
            values[0] = first.Value;
        }

        if (count > 1)
        {
            values[1] = second.Value;
        }

        return Slotted(Interpret(function, values, cancellation));
    }

    private async ValueTask<Slot> Slotted(ValueTask<ScriptValue> task)
        => Slot.From(await task);

    private async ValueTask<ScriptValue> Interpret(ScriptFunction function, ScriptValue?[] values, CancellationToken cancellation = default)
    {
        ExecutionFrame? previous = callStack.Current;
        ScriptType? returnType = function.ReturnType;
        ExecutionFrame frame = Enter(function.Name, returnType, cancellation);
        frame.Current = function.Span;
        try
        {
            IScriptScope scope = function.Scope.CreateChild();
            IReadOnlyList<ScriptParameter> parameters = function.Parameters;
            for (int index = 0; index < parameters.Count; index++)
            {
                ScriptParameter parameter = parameters[index];
                ScriptValue value = values[index] ?? (parameter.Default is null ? NullValue.Instance : await Eval(parameter.Default, scope, frame, parameter.Type));
                if (parameter.Type is not null)
                {
                    value = CoerceLazily(parameter.Type, value, CoercionKind.Parameter, parameter.Name, function.Name);
                }

                scope.Declare(parameter.Name, value, VariableKind.Let, parameter.Type);
            }

            ScriptValue result;
            if (function.ExpressionBody is not null)
            {
                result = await Eval(function.ExpressionBody, scope, frame, returnType ?? function.ExpectedResult);
            }
            else
            {
                Flow flow;
                try
                {
                    flow = await ExecBlock(function.Body!.Statements, scope, frame, returnType, true);
                }
                catch (FlowSignalException signal)
                {
                    flow = signal.Flow;
                }

                result = flow.Kind is FlowKind.Normal or FlowKind.Return
                    ? flow.Value
                    : throw ScriptException.ValueError($"'{(flow.Kind == FlowKind.Break ? "break" : "continue")}' is used outside of a loop in {function.Name}");
            }

            return returnType is null ? result : CoerceLazily(returnType, result, CoercionKind.Result, string.Empty, function.Name);
        }
        catch (ScriptException exception)
        {
            FillTrace(exception.Error, frame);
            throw new ScriptException(exception.Error);
        }
        finally
        {
            callStack.Current = previous;
        }
    }
}
