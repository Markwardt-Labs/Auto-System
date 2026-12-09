namespace Markwardt.ControlScript;

/// <summary>
/// The arguments of a call: positional values followed by named ones (a spread list is positional, a spread map is named).
/// </summary>
internal sealed record CallArguments
{
    /// <summary>
    /// Arguments that are empty.
    /// </summary>
    public static readonly CallArguments Empty = new();

    /// <summary>
    /// Creates arguments from positional values.
    /// </summary>
    /// <param name="positional">The values.</param>
    /// <returns>The arguments.</returns>
    public static CallArguments Of(params ScriptValue[] positional)
        => new() { Positional = positional };

    /// <summary>
    /// Creates arguments for a callback call, where a callee may declare fewer parameters than are passed.
    /// </summary>
    /// <param name="positional">The values.</param>
    /// <returns>The arguments.</returns>
    public static CallArguments Callback(params ScriptValue[] positional)
        => new() { Positional = positional, TrimExcess = true };

    /// <summary>
    /// Gets the positional values.
    /// </summary>
    public IReadOnlyList<ScriptValue> Positional { get; init; } = [];

    /// <summary>
    /// Gets the named values in call order.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> Named { get; init; } = [];

    /// <summary>
    /// Gets whether positional arguments beyond the callee's parameters are silently dropped (callbacks) rather than an error.
    /// </summary>
    public bool TrimExcess { get; init; }
}
