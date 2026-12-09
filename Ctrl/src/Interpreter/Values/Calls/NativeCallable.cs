namespace Markwardt.ControlScript;

/// <summary>
/// A callable implemented by a C# delegate.
/// </summary>
/// <param name="name">The name shown in descriptions.</param>
/// <param name="body">The implementation.</param>
internal sealed class NativeCallable(string name, Func<CallArguments, CancellationToken, ValueTask<ScriptValue>> body) : IScriptCallable
{
    /// <inheritdoc />
    public string Name { get; } = name;

    /// <inheritdoc />
    public ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
        => body(arguments, cancellation);
}
