namespace Markwardt.ControlScript;

/// <summary>
/// How a statement ended.
/// </summary>
internal enum FlowKind
{
    /// <summary>
    /// The statement completed and execution continues.
    /// </summary>
    Normal,

    /// <summary>
    /// A <c>break</c> leaves the nearest loop.
    /// </summary>
    Break,

    /// <summary>
    /// A <c>continue</c> starts the next iteration of the nearest loop.
    /// </summary>
    Continue,

    /// <summary>
    /// A <c>return</c> leaves the nearest function.
    /// </summary>
    Return,
}
