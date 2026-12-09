namespace Markwardt.ControlScript;

/// <summary>
/// Raises UI events: finds the handlers on a node and its ancestors and runs them as one scheduler task, so a batch of writes updates once.
/// </summary>
internal interface IUiEventDispatcher
{
    /// <summary>
    /// Raises an event on a node. Pointer and key events bubble to the ancestors until a handler calls <c>StopPropagation()</c>. Nothing starts when no handler is interested.
    /// </summary>
    /// <param name="window">The window the node belongs to.</param>
    /// <param name="node">The target node.</param>
    /// <param name="eventName">The event name.</param>
    /// <param name="fields">The payload.</param>
    /// <param name="before">Work to run first inside the same task, such as the write-back of a two-way binding. It receives the event, whose payload it may complete.</param>
    /// <returns>The event when a task was started, otherwise <see langword="null" />.</returns>
    UiEvent? Raise(IWindowInstance window, SceneNode node, string eventName, IReadOnlyList<KeyValuePair<string, ScriptValue>> fields, Func<UiEvent, ValueTask>? before = null);

    /// <summary>
    /// Raises a window event on the root of a window and waits for its handlers.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="eventName">The event name.</param>
    /// <param name="fields">The payload.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The event, so the caller can read whether it was cancelled.</returns>
    ValueTask<UiEvent> RaiseAndWait(IWindowInstance window, string eventName, IReadOnlyList<KeyValuePair<string, ScriptValue>> fields, CancellationToken cancellation = default);

    /// <summary>
    /// Runs a callable as a scheduler task with errors reported to the error sink.
    /// </summary>
    /// <param name="name">The task name.</param>
    /// <param name="window">The window the work belongs to, or <see langword="null" />.</param>
    /// <param name="work">The work.</param>
    /// <returns>The task.</returns>
    TaskHandle Start(string name, IWindowInstance? window, Func<CancellationToken, ValueTask> work);
}

/// <inheritdoc />
/// <param name="scheduler">The scheduler of the instance.</param>
/// <param name="errors">Receives the errors of handlers.</param>
/// <param name="enterInstance">Makes the instance current (its host context and UI runtime) for the flow of a handler task, or <see langword="null" /> when the host does not need it.</param>
internal sealed class UiEventDispatcher(IInstanceScheduler scheduler, IUiErrorSink errors, Func<IDisposable>? enterInstance = null) : IUiEventDispatcher
{
    private readonly HashSet<string> bubbling = ["Click", "DoubleClick", "RightClick", "Press", "Release", "PointerMove", "Wheel", "KeyDown", "KeyUp"];

    /// <inheritdoc />
    public UiEvent? Raise(IWindowInstance window, SceneNode node, string eventName, IReadOnlyList<KeyValuePair<string, ScriptValue>> fields, Func<UiEvent, ValueTask>? before = null)
    {
        List<(NodeBehavior Behavior, IScriptCallable Handler)> chain = Chain(window, node, eventName);
        if (chain.Count == 0 && before is null)
        {
            return null;
        }

        UiEvent uiEvent = new(eventName, fields);
        Start($"{eventName} on {node.Name ?? node.Kind.ToString()}", window, async token =>
        {
            if (before is not null)
            {
                await before(uiEvent);
            }

            foreach ((NodeBehavior _, IScriptCallable handler) in chain)
            {
                await Invoke(handler, uiEvent, token);
                if (uiEvent.IsStopped)
                {
                    break;
                }
            }
        });
        return uiEvent;
    }

    /// <inheritdoc />
    public async ValueTask<UiEvent> RaiseAndWait(IWindowInstance window, string eventName, IReadOnlyList<KeyValuePair<string, ScriptValue>> fields, CancellationToken cancellation = default)
    {
        UiEvent uiEvent = new(eventName, fields);
        List<(NodeBehavior Behavior, IScriptCallable Handler)> chain = Chain(window, window.Root, eventName);
        if (chain.Count == 0)
        {
            return uiEvent;
        }

        TaskHandle task = Start($"{eventName} on window", window, async token =>
        {
            foreach ((NodeBehavior _, IScriptCallable handler) in chain)
            {
                await Invoke(handler, uiEvent, token);
            }
        });
        try
        {
            await task.Wait(cancellation);
        }
        catch (ScriptException)
        {
        }
        return uiEvent;
    }

    /// <inheritdoc />
    public TaskHandle Start(string name, IWindowInstance? window, Func<CancellationToken, ValueTask> work)
        => scheduler.Start(
            async token =>
            {
                using IDisposable? scope = enterInstance?.Invoke();
                try
                {
                    await work(token);
                }
                catch (ScriptException exception) when (exception.Error.Kind.Name != "CancelledError")
                {
                    errors.Report(name, exception, window);
                    window?.ShowNotice(name, exception.Error.Message);
                }

                return NullValue.Instance;
            },
            name);

    private ValueTask<ScriptValue> Invoke(IScriptCallable handler, UiEvent uiEvent, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> parameters = handler is ScriptFunction function ? [.. function.Parameters.Select(parameter => parameter.Name)] : [];
        return handler.Invoke(uiEvent.ArgumentsFor(parameters), cancellation);
    }

    private List<(NodeBehavior Behavior, IScriptCallable Handler)> Chain(IWindowInstance window, SceneNode node, string eventName)
    {
        List<(NodeBehavior, IScriptCallable)> chain = [];
        bool bubbles = bubbling.Contains(eventName);
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            NodeBehavior? behavior = window.FindBehavior(current);
            if (behavior is not null)
            {
                foreach (IScriptCallable handler in behavior.HandlersFor(eventName))
                {
                    chain.Add((behavior, handler));
                }
            }

            if (!bubbles || behavior is { StopsBubbling: true })
            {
                break;
            }
        }

        return chain;
    }
}
