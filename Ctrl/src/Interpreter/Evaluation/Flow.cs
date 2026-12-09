namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of executing a statement: how it ended and the value it produced.
/// </summary>
/// <param name="Kind">How the statement ended.</param>
/// <param name="Value">The value of the statement (the last expression of a block, or the returned value).</param>
internal readonly record struct Flow(FlowKind Kind, ScriptValue Value)
{
    /// <summary>
    /// Gets a normal completion without a value.
    /// </summary>
    public static Flow None => new(FlowKind.Normal, NullValue.Instance);

    /// <summary>
    /// Creates a normal completion.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The flow.</returns>
    public static Flow Of(ScriptValue value)
        => new(FlowKind.Normal, value);

    /// <summary>
    /// Gets whether execution continues with the next statement.
    /// </summary>
    public bool IsNormal => Kind == FlowKind.Normal;
}
