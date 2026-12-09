namespace Markwardt.ControlScript;

/// <summary>
/// A resolved call: what to invoke and how to find the type each argument is expected to have.
/// </summary>
internal sealed record CallTarget
{
    /// <summary>
    /// Gets the name shown in errors.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the invocation.
    /// </summary>
    public required Func<CallArguments, CancellationToken, ValueTask<ScriptValue>> Invoke { get; init; }

    /// <summary>
    /// Gets the lookup of the expected type of an argument by position (or -1) and name, or <see langword="null" /> when types are unknown.
    /// </summary>
    public Func<int, string?, ScriptType?>? ExpectedType { get; init; }
}
