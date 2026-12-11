namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Window</c> handle scripts hold, returned by <c>Open</c> and bound to <c>thisWindow</c>: close, focus, minimize, maximize and restore, the title and size, waiting for a dialog-like window's result, and the named nodes of the window.
/// </summary>
/// <param name="owner">The window.</param>
internal sealed class WindowHandle(IWindowInstance owner) : TypeValue
{
    /// <inheritdoc />
    public override string Name => Window.Definition.Name;

    /// <inheritdoc />
    public override string TypeName => "Window";

    /// <summary>
    /// Gets the window the handle refers to. A hot reload points it at the window rebuilt in its place.
    /// </summary>
    public IWindowInstance Window { get; set; } = owner;

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => ReferenceEquals(this, other) || (other is WindowHandle handle && ReferenceEquals(handle.Window, Window));

    /// <inheritdoc />
    public override int ValueHash()
        => RuntimeHelpers.GetHashCode(Window.Definition);

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
    {
        switch (name)
        {
            case "Close":
                return Callable(name, async (arguments, token) => ConditionValue.Of(await Window.Close(Result(arguments), token)));
            case "Focus":
                return Sync(name, () => Window.Surface?.Focus());
            case "Minimize":
                return Sync(name, () => Window.Surface?.Minimize());
            case "Maximize":
                return Sync(name, () => Window.Surface?.Maximize());
            case "Restore":
                return Sync(name, () => Window.Surface?.Restore());
            case "SetTitle":
                return new FunctionValue(new NativeCallable(name, (arguments, _) =>
                {
                    Window.Values["Title"] = new TextValue(arguments.Positional.Count > 0 ? arguments.Positional[0].ToText() : string.Empty);
                    Window.Surface?.Apply("Title", Window.Values);
                    return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
                }));
            case "Wait":
                return Callable(name, async (_, token) => await Window.Wait(token));
            case "Title":
                return new TextValue(Window.Title);
            case "Width":
                return new IntegerValue(Window.Surface?.Width ?? ToInteger("Width", 640));
            case "Height":
                return new IntegerValue(Window.Surface?.Height ?? ToInteger("Height", 480));
            case "IsOpen":
                return ConditionValue.Of(Window.IsOpen);
            case "IsMaximized":
                return ConditionValue.Of(Window.Surface?.IsMaximized ?? false);
            case "IsMinimized":
                return ConditionValue.Of(Window.Surface?.IsMinimized ?? false);
            case "IsFocused":
                return ConditionValue.Of(Window.Surface?.IsFocused ?? false);
        }

        if (Window.Names.Find(name).Count > 0 || Window.Names.IsRepeated(name))
        {
            return new NodeRefValue(Window, Window.Names, name);
        }

        NameScope components = Window.Names.Components;
        if (!Window.Names.Has(name) && (components.Find(name).Count > 0 || components.IsRepeated(name)))
        {
            return new NodeRefValue(Window, components, name);
        }

        throw ScriptException.TypeError($"The window {Name} has no member '{name}'.{Window.Names.Names.Concat(components.Names).Distinct().Concat(["Close", "Focus", "Minimize", "Maximize", "Restore", "Title", "Width", "Height", "IsOpen", "IsMaximized", "IsMinimized", "Wait", "SetTitle"]).DidYouMean(name)}");
    }

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append("<Window ").Append(Name).Append(Window.IsOpen ? string.Empty : " closed").Append('>');

    private ScriptValue? Result(CallArguments arguments)
    {
        if (arguments.Positional.Count + arguments.Named.Count > 1 && !arguments.TrimExcess)
        {
            throw ScriptException.TypeError("Close takes at most one argument, the result");
        }

        if (arguments.Named.Count > 0 && arguments.Named[0].Key != "result")
        {
            throw ScriptException.TypeError($"Close has no parameter '{arguments.Named[0].Key}'; its parameter is 'result'");
        }

        return arguments.Positional.Count > 0 ? arguments.Positional[0] : arguments.Named.Count > 0 ? arguments.Named[0].Value : null;
    }

    private int ToInteger(string name, int fallback)
        => Window.Values.TryGetValue(name, out ScriptValue? value) && value is IntegerValue or NumberValue ? (int)(value is IntegerValue whole ? whole.Value : ((NumberValue)value).Value) : fallback;

    private FunctionValue Sync(string name, Action action)
        => new(new NativeCallable(name, (_, _) =>
        {
            action();
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }));

    private FunctionValue Callable(string name, Func<CallArguments, CancellationToken, ValueTask<ScriptValue>> body)
        => new(new NativeCallable(name, body));
}
