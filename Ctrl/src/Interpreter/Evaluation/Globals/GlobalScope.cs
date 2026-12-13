namespace Markwardt.ControlScript;

/// <summary>
/// The root scope of a program: per-program globals first, then everything the built-in registry offers (global functions, namespaces, enumerations and records).
/// </summary>
internal sealed class GlobalScope : IScriptScope
{
    /// <summary>
    /// Creates the root scope with the program's globals.
    /// </summary>
    /// <param name="registry">The built-in registry.</param>
    /// <param name="reactive">The reactive factory behind <c>Untrack</c> and <c>OnCleanup</c>.</param>
    /// <param name="secrets">The mask applied by <c>Dump</c>.</param>
    /// <param name="arguments">The strings the instance was started with.</param>
    public GlobalScope(IBuiltinRegistry registry, IReactiveFactory reactive, ISecretMask secrets, IReadOnlyList<string> arguments)
    {
        this.registry = registry;
        Define("arguments", ListValue.Of(arguments.Select(argument => new TextValue(argument))));
        Define("thisWindow", new PlaceholderHandle("Window"));
        Define("Dark", new ThemeValue("Dark"));
        Define("Light", new ThemeValue("Light"));
        Define("Dump", Native("Dump", (call, _) => ValueTask.FromResult<ScriptValue>(new TextValue(call.Positional.Count == 0 ? throw ScriptException.TypeError("Dump is missing the argument 'value'") : secrets.IsSecret(call.Positional[0]) ? secrets.Mask : call.Positional[0].Dump()))));
        Define("Untrack", Native("Untrack", (call, cancellation) =>
        {
            IScriptCallable action = call.Positional.Count > 0 && call.Positional[0] is FunctionValue function ? function.Callable : throw ScriptException.TypeError("Untrack needs a function");
            return ValueTask.FromResult(reactive.Untrack(() => action.Invoke(CallArguments.Empty, cancellation).CompleteSynchronously()));
        }));
        Define("OnCleanup", Native("OnCleanup", (call, cancellation) =>
        {
            IScriptCallable action = call.Positional.Count > 0 && call.Positional[0] is FunctionValue function ? function.Callable : throw ScriptException.TypeError("OnCleanup needs a function");
            reactive.OnCleanup(async () => await action.Invoke(CallArguments.Empty, cancellation));
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }));
    }

    private readonly IBuiltinRegistry registry;
    private readonly Dictionary<string, Variable> variables = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public string? Identity { get; set; }

    /// <inheritdoc />
    public IScriptScope? Parent => null;

    /// <inheritdoc />
    public int Version { get; private set; }

    /// <inheritdoc />
    public IEnumerable<string> VisibleNames => variables.Keys
        .Concat(registry.Namespaces)
        .Concat(registry.Functions.Where(function => function.Owner.Length == 0).Select(function => function.Name))
        .Concat(registry.Enumerations.Select(enumeration => enumeration.Name))
        .Concat(registry.Records.Select(record => record.Name));

    /// <summary>
    /// Adds or replaces a global value, such as <c>thisWindow</c> or <c>event</c> in a runtime that supplies its own.
    /// </summary>
    /// <param name="name">The global name.</param>
    /// <param name="value">The value.</param>
    public void Define(string name, ScriptValue value)
    {
        Variable variable = new(name, VariableKind.Definition);
        variable.Initialize(value);
        variables[name] = variable;
        Version++;
    }

    /// <inheritdoc />
    public Variable? FindLocal(string name)
    {
        if (variables.TryGetValue(name, out Variable? existing))
        {
            return existing;
        }

        ScriptValue? value = FromRegistry(name);
        if (value is null)
        {
            return null;
        }

        Variable variable = new(name, VariableKind.Definition);
        variable.Initialize(value);
        variables[name] = variable;
        return variable;
    }

    /// <inheritdoc />
    public Variable? Find(string name)
        => FindLocal(name);

    /// <inheritdoc />
    public Variable Add(Variable variable)
    {
        variables[variable.Name] = variable;
        Version++;
        return variable;
    }

    /// <inheritdoc />
    public Variable Declare(string name, ScriptValue value, VariableKind kind = VariableKind.Let, ScriptType? type = null)
    {
        Variable variable = new(name, kind, type);
        variable.Initialize(value);
        return Add(variable);
    }

    /// <inheritdoc />
    public IScriptScope CreateChild()
        => new ScriptScope(this);

    private FunctionValue Native(string name, Func<CallArguments, CancellationToken, ValueTask<ScriptValue>> body)
        => new(new NativeCallable(name, body));

    private ScriptValue? FromRegistry(string name)
    {
        if (registry.FindFunction(string.Empty, name) is BuiltinFunction function)
        {
            return new FunctionValue(new BuiltinCallable(function));
        }

        if (registry.Namespaces.Contains(name))
        {
            return new NamespaceValue(name, registry);
        }

        if (registry.FindEnumeration(name) is EnumerationType enumeration)
        {
            return enumeration;
        }

        return registry.FindRecord(name);
    }
}
