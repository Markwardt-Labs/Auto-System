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
        registry.FunctionTask(owner, "ReadLine()", "The next line of standard input, or null at the end.", async (_, cancellation) => await accessor.Current.Console.ReadLine(cancellation) is string line ? new StringValue(line) : NullValue.Instance, true);
        registry.FunctionTask(owner, "ReadAll()", "The rest of standard input.", async (_, cancellation) => await accessor.Current.Console.ReadAll(cancellation), true);
        registry.FunctionTask(owner, "WriteError(text)", "Writes a line to standard error.", async (arguments, cancellation) =>
        {
            await accessor.Current.Console.WriteError(arguments.As<ScriptValue>(0).ToText(), cancellation);
            return NullValue.Instance;
        });
    }
}
