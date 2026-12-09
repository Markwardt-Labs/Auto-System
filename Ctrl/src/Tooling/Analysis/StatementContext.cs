namespace Markwardt.ControlScript;

/// <summary>
/// Where a statement appears, which decides whether a state may be declared there.
/// </summary>
internal enum StatementContext
{
    /// <summary>
    /// At the top level of a file.
    /// </summary>
    TopLevel,

    /// <summary>
    /// Directly in the body of a window or component.
    /// </summary>
    EntityBody,

    /// <summary>
    /// Anywhere else.
    /// </summary>
    Other,
}
