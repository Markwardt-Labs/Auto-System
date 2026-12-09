namespace Markwardt.ControlScript;

/// <summary>
/// The <c>event</c> value a handler receives: a payload with a PascalCase field per payload parameter, plus <c>StopPropagation()</c> and, for window close events, <c>Cancel()</c>.
/// </summary>
/// <param name="eventName">The event name.</param>
/// <param name="fields">The payload fields in declaration order.</param>
internal sealed class UiEvent(string eventName, IReadOnlyList<KeyValuePair<string, ScriptValue>> fields) : TypeValue
{
    /// <inheritdoc />
    public override string Name { get; } = eventName;

    /// <inheritdoc />
    public override string TypeName => "Event";

    /// <summary>
    /// Gets the payload fields in declaration order.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> Fields { get; private set; } = fields;

    /// <summary>
    /// Gets whether a handler called <c>StopPropagation()</c>.
    /// </summary>
    public bool IsStopped { get; private set; }

    /// <summary>
    /// Gets whether a handler called <c>Cancel()</c>.
    /// </summary>
    public bool IsCancelled { get; private set; }

    /// <summary>
    /// Replaces the payload, for events whose payload is only known once the work that precedes the handlers has run.
    /// </summary>
    /// <param name="payload">The new fields.</param>
    public void Replace(IReadOnlyList<KeyValuePair<string, ScriptValue>> payload)
        => Fields = payload;

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
    {
        foreach (KeyValuePair<string, ScriptValue> field in Fields)
        {
            if (field.Key == name)
            {
                return field.Value;
            }
        }

        return name switch
        {
            "StopPropagation" => Method(name, () => IsStopped = true),
            "Cancel" => Method(name, () => IsCancelled = true),
            _ => throw ScriptException.TypeError($"The {Name} event has no member '{name}'.{Fields.Select(field => field.Key).DidYouMean(name)}"),
        };
    }

    /// <summary>
    /// Builds the arguments a handler is called with: a lone <c>event</c> parameter takes the whole payload, other parameters take the payload fields by name or position.
    /// </summary>
    /// <param name="parameters">The parameter names of the handler.</param>
    /// <returns>The arguments.</returns>
    public CallArguments ArgumentsFor(IReadOnlyList<string> parameters)
    {
        List<ScriptValue> values = [];
        for (int index = 0; index < parameters.Count; index++)
        {
            string name = parameters[index];
            if (name == "event")
            {
                values.Add(this);
                continue;
            }

            KeyValuePair<string, ScriptValue>? named = Fields.Cast<KeyValuePair<string, ScriptValue>?>().FirstOrDefault(field => string.Equals(field!.Value.Key, name, StringComparison.OrdinalIgnoreCase));
            values.Add(named?.Value ?? (index < Fields.Count ? Fields[index].Value : NullValue.Instance));
        }

        return CallArguments.Callback([.. values]);
    }

    private FunctionValue Method(string name, Action action)
        => new(new NativeCallable(name, (_, _) =>
        {
            action();
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }));
}
