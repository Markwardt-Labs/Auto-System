namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Console</c> namespace.
/// </summary>
/// <param name="accessor">Finds the calling instance and its terminal.</param>
internal sealed class ConsoleLibrary(IInstanceContextAccessor accessor) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Console";
        registry.FunctionTaskSlot(owner, "ReadLine()", "The next line of standard input, or null at the end.", async (_, cancellation) => await accessor.Current.Console.ReadLine(cancellation) is string line ? new TextValue(line) : NullValue.Instance, true);
        registry.FunctionTaskSlot(owner, "ReadAll()", "The rest of standard input.", async (_, cancellation) => await accessor.Current.Console.ReadAll(cancellation), true);
        registry.FunctionTaskSlot(owner, "WriteError(text)", "Writes a line to standard error.", async (arguments, cancellation) =>
        {
            await accessor.Current.Console.WriteError(arguments.As<ScriptValue>(0).ToText(), cancellation);
            return NullValue.Instance;
        });
    }
}
