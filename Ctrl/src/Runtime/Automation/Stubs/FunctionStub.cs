namespace Markwardt.ControlScript;

/// <summary>
/// The replacement a test installed on a function with <c>Automation.Stub</c>: it records every call and forwards the arguments to the replacement function.
/// </summary>
internal interface IFunctionStub
{
    /// <summary>
    /// Gets the argument lists of the calls made so far, each in parameter order with defaults filled in.
    /// </summary>
    IReadOnlyList<ListValue> Calls { get; }

    /// <summary>
    /// Records a call and runs the replacement.
    /// </summary>
    /// <param name="arguments">One entry per parameter of the replaced function, <see langword="null" /> where the default applies.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>What the replacement returned.</returns>
    ValueTask<ScriptValue> Invoke(IReadOnlyList<ScriptValue?> arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Replaces the function that answers the calls while keeping the recorded calls.
    /// </summary>
    /// <param name="callable">The new replacement.</param>
    void Replace(IScriptCallable callable);
}

/// <inheritdoc />
/// <param name="replacement">The function that answers the calls.</param>
/// <param name="parameters">The parameters of the replaced function.</param>
/// <param name="defaultFor">Evaluates the default of a parameter the call left out from its index and the values of the parameters before it by name, or <see langword="null" /> when defaults are already filled in.</param>
internal sealed class FunctionStub(IScriptCallable replacement, IReadOnlyList<StubParameter> parameters, Func<int, IReadOnlyDictionary<string, ScriptValue>, CancellationToken, ValueTask<ScriptValue?>>? defaultFor = null) : IFunctionStub
{
    private readonly List<ListValue> calls = [];
    private readonly Lock gate = new();
    private IScriptCallable current = replacement;

    /// <inheritdoc />
    public IReadOnlyList<ListValue> Calls
    {
        get
        {
            lock (gate)
            {
                return [.. calls];
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Invoke(IReadOnlyList<ScriptValue?> arguments, CancellationToken cancellation = default)
    {
        List<ScriptValue> filled = [];
        Dictionary<string, ScriptValue> known = new(StringComparer.Ordinal);
        for (int index = 0; index < parameters.Count; index++)
        {
            StubParameter parameter = parameters[index];
            if (parameter.IsCollector)
            {
                continue;
            }

            ScriptValue? value = index < arguments.Count ? arguments[index] : null;
            if (value is null && defaultFor is not null)
            {
                value = await defaultFor(index, known, cancellation);
            }

            value ??= NullValue.Instance;
            known[parameter.Name] = value;
            if (parameter.IsRest && value is ListValue rest)
            {
                filled.AddRange(rest.Items);
            }
            else
            {
                filled.Add(value);
            }
        }

        IScriptCallable target;
        lock (gate)
        {
            calls.Add(ListValue.Of(filled));
            target = current;
        }

        return await target.Invoke(CallArguments.Callback([.. filled]), cancellation);
    }

    /// <inheritdoc />
    public void Replace(IScriptCallable callable)
    {
        lock (gate)
        {
            current = callable;
        }
    }
}
