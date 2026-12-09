namespace Markwardt.ControlScript;

/// <summary>
/// An `if` statement in block or inline form.
/// </summary>
internal sealed record IfStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The `if` branch followed by the `else if` branches.
    /// </summary>
    public required IReadOnlyList<IfBranchSyntax> Branches { get; init; }

    /// <summary>
    /// The `else` body, if any.
    /// </summary>
    public BodySyntax? ElseBody { get; init; }

    /// <summary>
    /// True for the single line `if ... then ...` form.
    /// </summary>
    public bool IsInline { get; init; }
}
