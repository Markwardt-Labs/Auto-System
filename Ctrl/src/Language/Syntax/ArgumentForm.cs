namespace Markwardt.ControlScript;

/// <summary>
/// How the arguments of a node line were written.
/// </summary>
internal enum ArgumentForm
{
    /// <summary>
    /// No arguments.
    /// </summary>
    None,

    /// <summary>
    /// A parenthesized argument list.
    /// </summary>
    Call,

    /// <summary>
    /// A single literal after the name.
    /// </summary>
    Literal,

    /// <summary>
    /// A single name path after the name.
    /// </summary>
    Path,
}
