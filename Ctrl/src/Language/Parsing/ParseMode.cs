namespace Markwardt.ControlScript;

/// <summary>
/// What a source text is parsed as.
/// </summary>
internal enum ParseMode
{
    /// <summary>
    /// A whole file: imports, entities, declarations and statements.
    /// </summary>
    Module,

    /// <summary>
    /// A list of node body items.
    /// </summary>
    Nodes,

    /// <summary>
    /// A list of statements.
    /// </summary>
    Statements,
}
