namespace Markwardt.ControlScript;

/// <summary>
/// A declaration, function, effect or handler written in a node body.
/// </summary>
internal sealed record NodeStatementSyntax : NodeItemSyntax
{
    /// <summary>
    /// The statement.
    /// </summary>
    public required StatementSyntax Statement { get; init; }
}
