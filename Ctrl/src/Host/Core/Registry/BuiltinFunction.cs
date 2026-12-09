namespace Markwardt.ControlScript;

/// <summary>
/// A built-in global function, namespace function or method with the metadata <c>ctrl docs</c> and the analyzer use, and the argument binding that checks calls.
/// </summary>
internal sealed record BuiltinFunction
{
    /// <summary>
    /// Gets the owner: an empty string for a global, a namespace such as <c>Math</c>, or the type name of the receiver of a method.
    /// </summary>
    public required string Owner { get; init; }

    /// <summary>
    /// Gets the PascalCase name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the parameters in order.
    /// </summary>
    public required IReadOnlyList<BuiltinParameter> Parameters { get; init; }

    /// <summary>
    /// Gets the implementation, called with the bound arguments.
    /// </summary>
    public required Func<BoundArguments, CancellationToken, ValueTask<ScriptValue>> Implementation { get; init; }

    /// <summary>
    /// Gets the documentation summary.
    /// </summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>
    /// Gets whether the function is a method called on a value of the type <see cref="Owner"/>.
    /// </summary>
    public bool IsMethod { get; init; }

    /// <summary>
    /// Gets whether calling it is a suspension point.
    /// </summary>
    public bool Suspends { get; init; }

    /// <summary>
    /// Gets the name of the <c>Permission</c> member a call needs, or <see langword="null" />.
    /// </summary>
    public string? Permission { get; init; }

    /// <summary>
    /// Gets or sets the replacement a test installed with <c>Automation.Stub</c>, which receives the matched arguments instead of <see cref="Implementation"/>, or <see langword="null" />.
    /// </summary>
    public IFunctionStub? Stub { get; set; }

    /// <summary>
    /// Gets whether arbitrary named arguments are accepted and collected (as <c>Map</c> does).
    /// </summary>
    public bool AcceptsAnyNamed => Parameters.Any(parameter => parameter.IsNamedCollector);

    /// <summary>
    /// Gets the owner-qualified name.
    /// </summary>
    public string QualifiedName => Owner.Length == 0 ? Name : $"{Owner}.{Name}";

    /// <summary>
    /// Gets the signature as shown in documentation.
    /// </summary>
    public string Signature => $"{QualifiedName}({string.Join(", ", Parameters.Select(parameter => parameter.ToSignature()))})";

    /// <summary>
    /// Matches call arguments to parameters, applying defaults.
    /// </summary>
    /// <param name="receiver">The receiver of a method call, or <see langword="null" />.</param>
    /// <param name="arguments">The call arguments.</param>
    /// <returns>The bound arguments.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for an unknown, repeated or missing argument or too many positional arguments.</exception>
    public BoundArguments Bind(ScriptValue? receiver, CallArguments arguments)
    {
        ScriptValue?[] values = new ScriptValue?[Parameters.Count];
        bool[] provided = new bool[Parameters.Count];
        int restIndex = -1;
        int positionalCount = 0;
        for (int index = 0; index < Parameters.Count; index++)
        {
            if (Parameters[index].IsRest || Parameters[index].IsNamedCollector)
            {
                restIndex = Parameters[index].IsRest ? index : -1;
                break;
            }

            positionalCount++;
        }

        ListValue rest = new();
        for (int index = 0; index < arguments.Positional.Count; index++)
        {
            if (index < positionalCount)
            {
                values[index] = arguments.Positional[index];
                provided[index] = true;
            }
            else if (restIndex >= 0)
            {
                rest.Items.Add(arguments.Positional[index]);
            }
            else if (!arguments.TrimExcess)
            {
                throw ScriptException.TypeError($"{QualifiedName} takes at most {positionalCount} arguments but {arguments.Positional.Count} were given");
            }
        }

        List<KeyValuePair<string, ScriptValue>> extra = [];
        foreach (KeyValuePair<string, ScriptValue> named in arguments.Named)
        {
            int index = Parameters.ToList().FindIndex(parameter => parameter.Name == named.Key && !parameter.IsRest && !parameter.IsNamedCollector);
            if (index < 0)
            {
                if (!AcceptsAnyNamed)
                {
                    throw ScriptException.TypeError($"{QualifiedName} has no parameter '{named.Key}'.{Parameters.Select(parameter => parameter.Name).DidYouMean(named.Key)}");
                }

                extra.Add(named);
                continue;
            }

            if (provided[index])
            {
                throw ScriptException.TypeError($"{QualifiedName} received argument '{named.Key}' twice");
            }

            values[index] = named.Value;
            provided[index] = true;
        }

        for (int index = 0; index < Parameters.Count; index++)
        {
            BuiltinParameter parameter = Parameters[index];
            if (provided[index])
            {
                continue;
            }

            if (parameter.IsRest)
            {
                values[index] = rest;
            }
            else if (parameter.IsNamedCollector)
            {
                values[index] = NullValue.Instance;
            }
            else if (parameter.Default is not null)
            {
                values[index] = parameter.Default is ListValue ? new ListValue() : parameter.Default;
            }
            else if (parameter.IsOptional)
            {
                values[index] = NullValue.Instance;
            }
            else
            {
                throw ScriptException.TypeError($"{QualifiedName} is missing the argument '{parameter.Name}'");
            }
        }

        return new BoundArguments(this, receiver, [.. values.Select(value => value!)], provided, extra);
    }

    /// <summary>
    /// Binds the arguments and runs the function.
    /// </summary>
    /// <param name="receiver">The receiver of a method call, or <see langword="null" />.</param>
    /// <param name="arguments">The call arguments.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    public ValueTask<ScriptValue> Invoke(ScriptValue? receiver, CallArguments arguments, CancellationToken cancellation = default)
        => Stub is { } stub ? InvokeStub(stub, Bind(receiver, arguments), cancellation) : Implementation(Bind(receiver, arguments), cancellation);

    /// <summary>
    /// Wraps the function as a callable value, optionally bound to a receiver, so it can be passed to other functions.
    /// </summary>
    /// <param name="receiver">The receiver of a method, or <see langword="null" />.</param>
    /// <returns>The callable.</returns>
    public IScriptCallable ToCallable(ScriptValue? receiver = null)
        => new NativeCallable(QualifiedName, (arguments, cancellation) => Invoke(receiver, arguments, cancellation));

    private ValueTask<ScriptValue> InvokeStub(IFunctionStub stub, BoundArguments bound, CancellationToken cancellation)
        => stub.Invoke([.. Enumerable.Range(0, Parameters.Count).Select(index => (ScriptValue?)bound[index])], cancellation);
}
