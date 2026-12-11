namespace Markwardt.ControlScript;

/// <summary>
/// The members of a window entity (<c>MainWindow.Close()</c>, <c>MainWindow.Title</c>, <c>Editor.Open(card)</c>, <c>MainWindow.SearchBox</c>): they act on the open window of the definition, <c>Open</c> creates one, and <c>Ask</c> on a <c>hidden</c> window creates one and waits for its result.
/// </summary>
/// <param name="definition">The window definition.</param>
/// <param name="manager">The window manager.</param>
/// <param name="registry">The open windows.</param>
internal sealed class WindowEntityMembers(WindowDefinition definition, IWindowManager manager, IWindowRegistry registry) : IEntityMembers
{
    /// <inheritdoc />
    public ScriptValue GetMember(string name)
    {
        IWindowInstance? current = registry.Windows.LastOrDefault(window => ReferenceEquals(window.Definition, definition));
        if (name == "Open")
        {
            return new FunctionValue(new NativeCallable($"{definition.Name}.Open", async (arguments, token) => await manager.Open(definition, arguments, token)));
        }

        if (name == "Ask")
        {
            return definition.Syntax.IsHidden
                ? new FunctionValue(new NativeCallable($"{definition.Name}.Ask", async (arguments, token) => await manager.Ask(definition, arguments, token)))
                : throw ScriptException.TypeError($"Only a hidden window can be asked: {definition.Name} is not declared hidden");
        }

        if (current is null)
        {
            return name == "IsOpen" ? ConditionValue.False : name == "Focus" ? new FunctionValue(new NativeCallable($"{definition.Name}.Focus", async (arguments, token) => await manager.Open(definition, CallArguments.Empty, token))) : throw ScriptException.UnsupportedError($"{definition.Name}.{name} is not available: the window {definition.Name} is not open");
        }

        return current.Handle.GetMember(name);
    }
}
