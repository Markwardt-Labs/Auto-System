namespace Markwardt.ControlScript;

/// <summary>
/// A condition and the body that runs when it holds.
/// </summary>
internal sealed record IfBranchSyntax : SyntaxNode
{
    /// <summary>
    /// The condition.
    /// </summary>
    public required ExpressionSyntax Condition { get; init; }

    /// <summary>
    /// The branch body.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
