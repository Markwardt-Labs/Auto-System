namespace Markwardt.ControlScript;

/// <summary>
/// Carries a <c>break</c>, <c>continue</c> or <c>return</c> out of a block that was used as an expression, to the loop or function that owns it.
/// </summary>
/// <param name="flow">The flow being signalled.</param>
internal sealed class FlowSignalException(Flow flow) : Exception("A control flow statement left an expression block")
{
    /// <summary>
    /// Gets the flow being signalled.
    /// </summary>
    public Flow Flow { get; } = flow;
}
