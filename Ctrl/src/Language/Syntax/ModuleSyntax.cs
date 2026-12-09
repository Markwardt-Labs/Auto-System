namespace Markwardt.ControlScript;

/// <summary>
/// The root of a source parsed as a module or as a statement list.
/// </summary>
internal sealed record ModuleSyntax : RootSyntax
{
    /// <summary>
    /// The top level items in source order.
    /// </summary>
    public required IReadOnlyList<StatementSyntax> Statements { get; init; }
}
