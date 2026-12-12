namespace Markwardt.ControlScript;

/// <summary>
/// A function written in a script: a declaration, a lambda or an event handler body, closed over the scope it was created in.
/// </summary>
internal sealed class ScriptFunction : IScriptCallable
{
    /// <summary>
    /// Runs the function itself, past the debounce, for the debouncer to call when the quiet period is over.
    /// </summary>
    /// <param name="function">The function.</param>
    private sealed class BoundCallable(ScriptFunction function) : IScriptCallable
    {
        /// <inheritdoc />
        public string Name => function.Name;

        /// <inheritdoc />
        public ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
            => function.InvokeBound(function.Bind(arguments), cancellation);
    }

    /// <summary>
    /// Creates a function.
    /// </summary>
    /// <param name="name">The name shown in stack traces.</param>
    /// <param name="parameters">The parameter syntax.</param>
    /// <param name="body">The statement body, or <see langword="null" /> when <paramref name="expressionBody"/> is used.</param>
    /// <param name="expressionBody">The body of a lambda, or <see langword="null" />.</param>
    /// <param name="returnTypeSyntax">The declared return type, or <see langword="null" />.</param>
    /// <param name="scope">The scope the function closes over.</param>
    /// <param name="runner">Executes the body.</param>
    /// <param name="types">Resolves the annotations on first call.</param>
    /// <param name="span">Where the function is declared.</param>
    public ScriptFunction(string name, IReadOnlyList<ParameterSyntax> parameters, BodySyntax? body, ExpressionSyntax? expressionBody, TypeSyntax? returnTypeSyntax, IScriptScope scope, IFunctionRunner runner, ITypeResolver types, SourceSpan span)
    {
        Name = name;
        ParameterSyntaxes = parameters;
        Body = body;
        ExpressionBody = expressionBody;
        this.returnTypeSyntax = returnTypeSyntax;
        Scope = scope;
        this.runner = runner;
        this.types = types;
        Span = span;
    }

    private readonly IFunctionRunner runner;
    private int? requiredArguments;
    private readonly ITypeResolver types;
    private readonly TypeSyntax? returnTypeSyntax;
    private SemaphoreSlim? queue;
    private Lock? debounceGate;
    private IScriptCallable? debounced;
    private int running;
    private IReadOnlyList<ScriptParameter>? resolved;
    private ScriptType? returnType;
    private bool returnTypeResolved;
    private int? restIndex;

    /// <inheritdoc />
    public string Name { get; }

    /// <summary>
    /// Gets the scope the function closes over.
    /// </summary>
    public IScriptScope Scope { get; }

    /// <summary>
    /// Gets where the function is declared.
    /// </summary>
    public SourceSpan Span { get; }

    /// <summary>
    /// Gets the statement body, or <see langword="null" /> for a lambda.
    /// </summary>
    public BodySyntax? Body { get; }

    /// <summary>
    /// Gets the expression body of a lambda, or <see langword="null" />.
    /// </summary>
    public ExpressionSyntax? ExpressionBody { get; }

    /// <summary>
    /// Gets the parameter syntax.
    /// </summary>
    public IReadOnlyList<ParameterSyntax> ParameterSyntaxes { get; }

    /// <summary>
    /// Gets how many positional arguments a caller must pass: the parameters without a default. A required parameter after a rest parameter can never be passed by position.
    /// </summary>
    public int RequiredArgumentCount
    {
        get
        {
            if (requiredArguments is int known)
            {
                return known;
            }

            int required = ParameterSyntaxes.Count(parameter => !parameter.IsRest && parameter.Default is null);
            requiredArguments = ParameterSyntaxes.SkipWhile(parameter => !parameter.IsRest).Any(parameter => !parameter.IsRest && parameter.Default is null) ? int.MaxValue : required;
            return requiredArguments.Value;
        }
    }

    /// <summary>
    /// Gets how many positional arguments the function takes, or <see cref="int.MaxValue" /> with a rest parameter.
    /// </summary>
    public int PositionalCapacity => ParameterSyntaxes.Any(parameter => parameter.IsRest) ? int.MaxValue : ParameterSyntaxes.Count;

    /// <summary>
    /// Gets whether the body is a list of statements run in the scope itself, such as the statements of a module, instead of a function body with a scope of its own.
    /// </summary>
    public bool IsModuleLevel { get; init; }

    /// <summary>
    /// Gets the type a lambda's body is expected to give, from the function type it was written for. It guides enumeration shorthand and is not checked.
    /// </summary>
    public ScriptType? ExpectedResult { get; init; }

    /// <summary>
    /// Gets the doc comment, or <see langword="null" />.
    /// </summary>
    public string? Documentation { get; init; }

    /// <summary>
    /// Gets whether calls made while one runs are ignored and return null (<c>@Exclusive</c>).
    /// </summary>
    public bool IsExclusive { get; init; }

    /// <summary>
    /// Gets whether calls run one at a time in arrival order (<c>@Queued</c>).
    /// </summary>
    public bool IsQueued { get; init; }

    /// <summary>
    /// Gets the <c>@Debounced</c> delay, or <see langword="null" />.
    /// </summary>
    public DurationValue? DebounceDelay { get; init; }

    /// <summary>
    /// Gets the policies that enforce <c>@Debounced</c>, or <see langword="null" /> when the function runs outside an instance and the annotation is metadata only.
    /// </summary>
    public IFunctionPolicies? Policies { get; init; }

    /// <summary>
    /// Gets or sets the replacement a test installed with <c>Automation.Stub</c>, which receives the matched arguments instead of the body, or <see langword="null" />.
    /// </summary>
    public IFunctionStub? Stub { get; set; }

    /// <summary>
    /// Gets the parameters with their annotations resolved; an unknown annotation name fails on first access.
    /// </summary>
    public IReadOnlyList<ScriptParameter> Parameters => resolved ??= [.. ParameterSyntaxes.Select(syntax => new ScriptParameter
    {
        Name = syntax.Name,
        Syntax = syntax,
        IsRest = syntax.IsRest,
        Default = syntax.Default,
        Type = syntax.Type is null ? null : types.Resolve(syntax.Type, Scope),
    })];

    /// <summary>
    /// Gets the position of the rest parameter, or -1.
    /// </summary>
    public int RestIndex => restIndex ??= Parameters.ToList().FindIndex(parameter => parameter.IsRest);

    /// <summary>
    /// Gets what executes the body.
    /// </summary>
    public IFunctionRunner Runner => runner;

    /// <summary>
    /// Gets or sets the compiled body, once <see cref="IsCompilationTried"/> is set; <see langword="null" /> when the interpreter runs the body.
    /// </summary>
    public CompiledBody? Code { get; set; }

    /// <summary>
    /// Gets or sets whether compiling the body has been tried.
    /// </summary>
    public bool IsCompilationTried { get; set; }

    /// <summary>
    /// Gets or sets how the evaluator calls this function, kept so that a call does not rebuild it.
    /// </summary>
    public CallTarget? Target { get; set; }

    /// <summary>
    /// Gets the declared return type, or <see langword="null" />.
    /// </summary>
    public ScriptType? ReturnType
    {
        get
        {
            if (!returnTypeResolved)
            {
                returnType = returnTypeSyntax is null ? null : types.Resolve(returnTypeSyntax, Scope);
                returnTypeResolved = true;
            }

            return returnType;
        }
    }

    private IScriptCallable? Debouncer
    {
        get
        {
            if (DebounceDelay is null || Policies is null)
            {
                return null;
            }

            lock (LazyInitializer.EnsureInitialized(ref debounceGate, () => new Lock()))
            {
                return debounced ??= Policies.Debounced(new BoundCallable(this), DebounceDelay.ToTimeSpan());
            }
        }
    }

    /// <summary>
    /// Gets the type a call argument is expected to have, used to resolve <c>.Member</c> shorthands.
    /// </summary>
    /// <param name="position">The index among the positional arguments, or -1 for a named argument.</param>
    /// <param name="name">The argument name for a named argument.</param>
    /// <returns>The annotation, or <see langword="null" />.</returns>
    public ScriptType? ExpectedArgumentType(int position, string? name)
    {
        IReadOnlyList<ScriptParameter> parameters = Parameters;
        if (name is not null)
        {
            return parameters.FirstOrDefault(parameter => parameter.Name == name && !parameter.IsRest)?.Type;
        }

        if (RestIndex >= 0 && position >= RestIndex)
        {
            return parameters[RestIndex].ItemType;
        }

        return position >= 0 && position < parameters.Count ? parameters[position].Type : null;
    }

    /// <summary>
    /// Matches call arguments to the parameters.
    /// </summary>
    /// <param name="arguments">The call arguments.</param>
    /// <returns>One entry per parameter, <see langword="null" /> where the default applies.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for too many, unknown, repeated or missing arguments.</exception>
    public ScriptValue?[] Bind(CallArguments arguments)
    {
        Slot[] slots = BindSlots(arguments);
        ScriptValue?[] values = new ScriptValue?[slots.Length];
        for (int index = 0; index < values.Length; index++)
        {
            values[index] = slots[index].Value;
        }

        return values;
    }

    /// <summary>
    /// Matches call arguments to the parameters, keeping an integer, a number or a condition unboxed.
    /// </summary>
    /// <param name="arguments">The call arguments.</param>
    /// <returns>One entry per parameter, empty where the default applies.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for too many, unknown, repeated or missing arguments.</exception>
    public Slot[] BindSlots(CallArguments arguments)
    {
        IReadOnlyList<ScriptParameter> parameters = Parameters;
        Slot[] values = new Slot[parameters.Count];
        int positionalCount = RestIndex >= 0 ? RestIndex : parameters.Count;
        ListValue? rest = RestIndex >= 0 ? new() : null;
        Slot[] positional = arguments.PositionalSlots;
        for (int index = 0; index < positional.Length; index++)
        {
            if (index < positionalCount)
            {
                values[index] = positional[index];
            }
            else if (rest is not null)
            {
                rest.Items.AddSlot(positional[index]);
            }
            else if (!arguments.TrimExcess)
            {
                throw ScriptException.TypeError($"{Name} takes at most {positionalCount} arguments but {positional.Length} were given");
            }
        }

        KeyValuePair<string, Slot>[] namedSlots = arguments.NamedSlots;
        for (int position = 0; position < namedSlots.Length; position++)
        {
            KeyValuePair<string, Slot> named = namedSlots[position];
            int index = parameters.ToList().FindIndex(parameter => parameter.Name == named.Key && !parameter.IsRest);
            if (index < 0)
            {
                throw ScriptException.TypeError($"{Name} has no parameter '{named.Key}'.{parameters.Where(parameter => !parameter.IsRest).Select(parameter => parameter.Name).DidYouMean(named.Key)}");
            }

            if (!values[index].IsEmpty)
            {
                throw ScriptException.TypeError($"{Name} received argument '{named.Key}' twice");
            }

            values[index] = named.Value;
        }

        for (int index = 0; index < parameters.Count; index++)
        {
            if (!values[index].IsEmpty)
            {
                continue;
            }

            if (parameters[index].IsRest)
            {
                values[index] = Slot.FromReference(rest!);
            }
            else if (parameters[index].IsRequired)
            {
                throw ScriptException.TypeError($"{Name} is missing the argument '{parameters[index].Name}'");
            }
        }

        return values;
    }

    /// <summary>
    /// Calls the function as a callback with up to two positional arguments held in slots: extra ones are dropped when it declares fewer parameters. An integer, a number or a condition goes in and out unboxed
    /// unless the function carries a policy, a stub or a rest parameter, which take the general path.
    /// </summary>
    /// <param name="first">The first argument.</param>
    /// <param name="second">The second argument.</param>
    /// <param name="count">How many arguments are passed, zero to two.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    public ValueTask<Slot> InvokeCallback(Slot first, Slot second, int count, CancellationToken cancellation = default)
    {
        int passed = Math.Min(count, Parameters.Count);
        if (Stub is null && !IsExclusive && !IsQueued && Debouncer is null && RestIndex < 0 && passed >= RequiredArgumentCount)
        {
            return runner.Run(this, first, second, passed, cancellation);
        }

        return Boxed(Invoke(CallArguments.Callback(count == 2 ? [first.Value!, second.Value!] : count == 1 ? [first.Value!] : []), cancellation));
    }

    private async ValueTask<Slot> Boxed(ValueTask<ScriptValue> task)
        => Slot.From(await task);

    /// <inheritdoc />
    public ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
    {
        ScriptValue?[] values = Bind(arguments);
        if (Stub is { } stub)
        {
            return stub.Invoke(values, cancellation);
        }

        return Debouncer is { } debouncer ? debouncer.Invoke(arguments, cancellation) : InvokeBound(values, cancellation);
    }

    /// <summary>
    /// Calls the function with arguments that are already matched to the parameters, as the command line binder does.
    /// </summary>
    /// <param name="values">One entry per parameter, <see langword="null" /> where the default applies.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    public ValueTask<ScriptValue> InvokeBound(ScriptValue?[] values, CancellationToken cancellation = default)
        => IsExclusive || IsQueued ? InvokeGuarded(values, cancellation) : runner.Run(this, values, cancellation);

    private async ValueTask<ScriptValue> InvokeGuarded(ScriptValue?[] values, CancellationToken cancellation = default)
    {
        if (IsExclusive)
        {
            if (Interlocked.CompareExchange(ref running, 1, 0) != 0)
            {
                return NullValue.Instance;
            }

            try
            {
                return await runner.Run(this, values, cancellation);
            }
            finally
            {
                Interlocked.Exchange(ref running, 0);
            }
        }

        SemaphoreSlim line = LazyInitializer.EnsureInitialized(ref queue, () => new SemaphoreSlim(1, 1));
        await line.WaitAsync(cancellation);
        try
        {
            return await runner.Run(this, values, cancellation);
        }
        finally
        {
            line.Release();
        }
    }
}
