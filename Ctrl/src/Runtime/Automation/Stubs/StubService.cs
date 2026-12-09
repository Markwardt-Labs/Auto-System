namespace Markwardt.ControlScript;

/// <summary>
/// Installs stubs on the functions of one run and reports the calls they received. A run has one service, so a restarted instance starts without stubs.
/// </summary>
internal interface IStubService
{
    /// <summary>
    /// Replaces a built-in or script function for the rest of the run.
    /// </summary>
    /// <param name="target">The function to replace, such as <c>Http.Post</c>.</param>
    /// <param name="replacement">The function that answers its calls; it may declare fewer parameters than the target.</param>
    /// <exception cref="ScriptException">A <c>TypeError</c> when a value is not a function, the target cannot be replaced or the replacement declares more parameters than the target.</exception>
    void Install(ScriptValue target, ScriptValue replacement);

    /// <summary>
    /// Lists the calls a stubbed function received.
    /// </summary>
    /// <param name="target">The stubbed function.</param>
    /// <returns>A list of argument lists, in parameter order with defaults filled in.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> when the function is not stubbed.</exception>
    ListValue CallsTo(ScriptValue target);

    /// <summary>
    /// Removes every stub installed by this service.
    /// </summary>
    void Reset();
}

/// <inheritdoc />
/// <param name="evaluator">Evaluates the defaults of script function parameters.</param>
internal sealed class StubService(Func<IEvaluator?> evaluator) : IStubService
{
    private readonly Dictionary<object, IFunctionStub> stubs = new(ReferenceEqualityComparer.Instance);
    private readonly List<Action> removers = [];
    private readonly Lock gate = new();

    /// <inheritdoc />
    public void Install(ScriptValue target, ScriptValue replacement)
    {
        IScriptCallable replacing = Callable(replacement) ?? throw ScriptException.TypeError($"Automation.Stub needs a function as the replacement but got {replacement.TypeName}");
        switch (Callable(target))
        {
            case BuiltinCallable { Function: { IsMethod: false } function }:
                Check(function.QualifiedName, function.Parameters.Count(parameter => !parameter.IsNamedCollector), function.Parameters.Any(parameter => parameter.IsRest), replacing);
                Place(function, replacing, [.. function.Parameters.Select(parameter => new StubParameter { Name = parameter.Name, IsRest = parameter.IsRest, IsCollector = parameter.IsNamedCollector })], null, stub => function.Stub = stub, () => function.Stub = null, function.Stub);
                break;
            case ScriptFunction function:
                Check(function.Name, function.Parameters.Count, function.Parameters.Any(parameter => parameter.IsRest), replacing);
                Place(function, replacing, [.. function.Parameters.Select(parameter => new StubParameter { Name = parameter.Name, IsRest = parameter.IsRest })], (index, known, cancellation) => DefaultOf(function, index, known, cancellation), stub => function.Stub = stub, () => function.Stub = null, function.Stub);
                break;
            case null:
                throw ScriptException.TypeError($"Automation.Stub needs a function to replace but got {target.TypeName}");
            default:
                throw ScriptException.TypeError("Automation.Stub can replace built-in functions such as Http.Post and functions declared in the script, not methods or other callables");
        }
    }

    /// <inheritdoc />
    public ListValue CallsTo(ScriptValue target)
    {
        object key = Callable(target) switch
        {
            BuiltinCallable callable => callable.Function,
            ScriptFunction function => function,
            _ => throw ScriptException.TypeError($"Automation.CallsTo needs a function but got {target.TypeName}"),
        };
        lock (gate)
        {
            return stubs.TryGetValue(key, out IFunctionStub? stub)
                ? ListValue.Of(stub.Calls.Select(call => (ScriptValue)ListValue.Of(call.Items)))
                : throw ScriptException.ValueError($"{Describe(key)} is not stubbed, so no calls to it were recorded; install a stub with Automation.Stub first");
        }
    }

    /// <inheritdoc />
    public void Reset()
    {
        lock (gate)
        {
            foreach (Action remove in removers)
            {
                remove();
            }

            removers.Clear();
            stubs.Clear();
        }
    }

    private IScriptCallable? Callable(ScriptValue value)
        => (value as FunctionValue)?.Callable is { } callable ? callable is TypedCallable typed ? typed.Inner : callable : null;

    private string Describe(object key)
        => key is BuiltinFunction builtin ? builtin.QualifiedName : ((ScriptFunction)key).Name;

    private void Check(string name, int allowed, bool hasRest, IScriptCallable replacement)
    {
        if (replacement is ScriptFunction script && !hasRest && script.Parameters.Count > allowed)
        {
            throw ScriptException.TypeError($"The stub declares {script.Parameters.Count} parameters but {name} takes {allowed}; a stub may declare fewer parameters, not more");
        }
    }

    private void Place(object key, IScriptCallable replacement, IReadOnlyList<StubParameter> parameters, Func<int, IReadOnlyDictionary<string, ScriptValue>, CancellationToken, ValueTask<ScriptValue?>>? defaults, Action<IFunctionStub> attach, Action detach, IFunctionStub? existing)
    {
        lock (gate)
        {
            if (existing is not null && stubs.TryGetValue(key, out IFunctionStub? known) && ReferenceEquals(known, existing))
            {
                known.Replace(replacement);
                return;
            }

            FunctionStub stub = new(replacement, parameters, defaults);
            stubs[key] = stub;
            attach(stub);
            removers.Add(detach);
        }
    }

    private async ValueTask<ScriptValue?> DefaultOf(ScriptFunction function, int index, IReadOnlyDictionary<string, ScriptValue> known, CancellationToken cancellation)
    {
        ScriptParameter parameter = function.Parameters[index];
        IEvaluator? current = evaluator();
        if (parameter.Default is null || current is null)
        {
            return null;
        }

        IScriptScope scope = function.Scope.CreateChild();
        foreach (KeyValuePair<string, ScriptValue> earlier in known)
        {
            scope.Declare(earlier.Key, earlier.Value);
        }

        return await current.Evaluate(parameter.Default, scope, parameter.Type, $"default of {parameter.Name}", cancellation);
    }
}
