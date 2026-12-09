namespace Markwardt.ControlScript;

/// <summary>
/// A condition and the node block shown when it holds.
/// </summary>
internal sealed record NodeBranchSyntax : SyntaxNode
{
    /// <summary>
    /// The condition.
    /// </summary>
    public required ExpressionSyntax Condition { get; init; }

    /// <summary>
    /// The nodes.
    /// </summary>
    public required NodeBlockSyntax Block { get; init; }
}
