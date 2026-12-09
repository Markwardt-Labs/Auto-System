namespace Markwardt.ControlScript;

/// <summary>
/// A node level `match`.
/// </summary>
internal sealed record NodeMatchSyntax : NodeItemSyntax
{
    /// <summary>
    /// The matched expression.
    /// </summary>
    public required ExpressionSyntax Subject { get; init; }

    /// <summary>
    /// The arms in source order.
    /// </summary>
    public required IReadOnlyList<NodeMatchArmSyntax> Arms { get; init; }
}
