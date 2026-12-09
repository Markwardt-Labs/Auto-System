namespace Markwardt.ControlScript;

/// <summary>
/// The instance-level <c>on</c> handlers of the current program: <c>Prepare</c>, <c>Start</c>, <c>Stop</c>, <c>Message</c>, <c>Reload</c> and <c>Error</c>.
/// </summary>
internal interface IHandlerSet
{
    /// <summary>
    /// Replaces the handlers with those of a program.
    /// </summary>
    /// <param name="program">The program.</param>
    void Load(IScriptProgram program);

    /// <summary>
    /// Tells whether at least one handler exists for an event.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <returns>Whether a handler exists.</returns>
    bool Has(string eventName);

    /// <summary>
    /// Runs the handlers of an event one after the other, in declaration order. A handler that throws stops the run and the error propagates.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="arguments">The arguments, such as the message.</param>
    /// <param name="cancellation">Cancels the run.</param>
    /// <returns>A task completing when every handler ran.</returns>
    ValueTask Run(string eventName, IReadOnlyList<ScriptValue> arguments, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class HandlerSet : IHandlerSet
{
    private readonly Lock gate = new();
    private Dictionary<string, List<ScriptFunction>> handlers = [];

    /// <inheritdoc />
    public void Load(IScriptProgram program)
    {
        Dictionary<string, List<ScriptFunction>> loaded = [];
        foreach (HandlerDefinition definition in program.Definitions.OfType<HandlerDefinition>())
        {
            ScriptFunction function = program.Evaluator.CreateHandler($"on {definition.Name}", definition.Syntax.Parameters, definition.Syntax.Body, definition.Scope);
            if (!loaded.TryGetValue(definition.Name, out List<ScriptFunction>? list))
            {
                list = [];
                loaded[definition.Name] = list;
            }

            list.Add(function);
        }

        lock (gate)
        {
            handlers = loaded;
        }
    }

    /// <inheritdoc />
    public bool Has(string eventName)
    {
        lock (gate)
        {
            return handlers.ContainsKey(eventName);
        }
    }

    /// <inheritdoc />
    public async ValueTask Run(string eventName, IReadOnlyList<ScriptValue> arguments, CancellationToken cancellation = default)
    {
        List<ScriptFunction> list;
        lock (gate)
        {
            list = handlers.TryGetValue(eventName, out List<ScriptFunction>? found) ? [.. found] : [];
        }

        foreach (ScriptFunction handler in list)
        {
            await handler.Invoke(CallArguments.Callback([.. arguments]), cancellation);
        }
    }
}
