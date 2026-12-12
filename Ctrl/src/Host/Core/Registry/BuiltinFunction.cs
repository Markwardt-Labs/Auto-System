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
    /// Gets the synchronous implementation that returns its result in a slot, or <see langword="null" /> when the function suspends or is written against <see cref="Implementation"/> only. The bytecode machine
    /// calls it with the arguments still in slots, so an integer, a number or a condition goes in and out without being boxed.
    /// </summary>
    public Func<BoundArguments, Slot>? Direct { get; init; }

    /// <summary>
    /// Gets the asynchronous implementation that returns its result in a slot, or <see langword="null" /> when the function is written against <see cref="Implementation"/> only.
    /// </summary>
    public Func<BoundArguments, CancellationToken, ValueTask<Slot>>? DirectTask { get; init; }

    /// <summary>
    /// Gets or sets whether <see cref="Direct"/> keeps no reference to its arguments once it has returned and never calls back into a script, so the caller may use the same arguments object again.
    /// </summary>
    public bool IsTransient { get; set; }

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
        return Bind(receiver, arguments.PositionalSlots, arguments.NamedSlots, arguments.TrimExcess);
    }

    /// <summary>
    /// Matches positional arguments held in slots to parameters, applying defaults.
    /// </summary>
    /// <param name="receiver">The receiver of a method call, or <see langword="null" />.</param>
    /// <param name="positional">The positional arguments.</param>
    /// <param name="named">The named arguments.</param>
    /// <param name="trimExcess">Whether positional arguments beyond the parameters are dropped rather than an error.</param>
    /// <returns>The bound arguments.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for an unknown, repeated or missing argument or too many positional arguments.</exception>
    public BoundArguments Bind(ScriptValue? receiver, ReadOnlySpan<Slot> positional, IReadOnlyList<KeyValuePair<string, Slot>>? named = null, bool trimExcess = false)
    {
        Slot[] values = new Slot[Parameters.Count];
        ulong provided = Fill(values, positional, named, trimExcess, out List<KeyValuePair<string, ScriptValue>>? extra);
        return new BoundArguments(this, receiver, values, provided, extra ?? []);
    }

    /// <summary>
    /// Matches positional arguments to parameters in an arguments object that is used again, which only a function with <see cref="IsTransient"/> allows.
    /// </summary>
    /// <param name="reused">The arguments to write into.</param>
    /// <param name="receiver">The receiver of a method call, or <see langword="null" />.</param>
    /// <param name="positional">The positional arguments.</param>
    /// <exception cref="ScriptException">A <c>TypeError</c> for a missing argument or too many positional arguments.</exception>
    public void Rebind(BoundArguments reused, ScriptValue? receiver, ReadOnlySpan<Slot> positional)
    {
        Slot[] values = reused.Buffer(Parameters.Count);
        reused.Reuse(this, receiver, Fill(values, positional, null, false, out _));
    }

    // Writes one value for each parameter and gives the bits of those the caller provided.
    private ulong Fill(Slot[] values, ReadOnlySpan<Slot> positional, IReadOnlyList<KeyValuePair<string, Slot>>? named, bool trimExcess, out List<KeyValuePair<string, ScriptValue>>? extra)
    {
        ulong provided = 0;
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

        ListValue? rest = restIndex >= 0 ? new() : null;
        for (int index = 0; index < positional.Length; index++)
        {
            if (index < positionalCount)
            {
                values[index] = positional[index];
                provided |= 1UL << index;
            }
            else if (rest is not null)
            {
                rest.Items.AddSlot(positional[index]);
            }
            else if (!trimExcess)
            {
                throw ScriptException.TypeError($"{QualifiedName} takes at most {positionalCount} arguments but {positional.Length} were given");
            }
        }

        extra = null;
        foreach (KeyValuePair<string, Slot> pair in named ?? [])
        {
            int index = Parameters.ToList().FindIndex(parameter => parameter.Name == pair.Key && !parameter.IsRest && !parameter.IsNamedCollector);
            if (index < 0)
            {
                if (!AcceptsAnyNamed)
                {
                    throw ScriptException.TypeError($"{QualifiedName} has no parameter '{pair.Key}'.{Parameters.Select(parameter => parameter.Name).DidYouMean(pair.Key)}");
                }

                (extra ??= []).Add(new(pair.Key, pair.Value.Value!));
                continue;
            }

            if ((provided & (1UL << index)) != 0)
            {
                throw ScriptException.TypeError($"{QualifiedName} received argument '{pair.Key}' twice");
            }

            values[index] = pair.Value;
            provided |= 1UL << index;
        }

        for (int index = 0; index < Parameters.Count; index++)
        {
            BuiltinParameter parameter = Parameters[index];
            if ((provided & (1UL << index)) != 0)
            {
                continue;
            }

            if (parameter.IsRest)
            {
                values[index] = Slot.FromReference(rest!);
            }
            else if (parameter.IsNamedCollector)
            {
                values[index] = Slot.Null;
            }
            else if (parameter.Default is not null)
            {
                values[index] = Slot.From(parameter.Default is ListValue ? new ListValue() : parameter.Default);
            }
            else if (parameter.IsOptional)
            {
                values[index] = Slot.Null;
            }
            else
            {
                throw ScriptException.TypeError($"{QualifiedName} is missing the argument '{parameter.Name}'");
            }
        }

        return provided;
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
