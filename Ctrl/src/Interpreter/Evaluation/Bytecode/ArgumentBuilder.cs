namespace Markwardt.ControlScript;

/// <summary>
/// The arguments of a call being gathered by the machine when some of them are spread, so their number is not known when compiling.
/// </summary>
internal sealed class ArgumentBuilder
{
    /// <summary>
    /// Gets the positional arguments.
    /// </summary>
    public List<ScriptValue> Positional { get; } = [];

    /// <summary>
    /// Gets the named arguments.
    /// </summary>
    public List<KeyValuePair<string, ScriptValue>> Named { get; } = [];

    /// <summary>
    /// Gets the gathered arguments as a call receives them.
    /// </summary>
    /// <returns>The arguments.</returns>
    public CallArguments ToArguments()
        => new() { Positional = Positional, Named = Named };
}
