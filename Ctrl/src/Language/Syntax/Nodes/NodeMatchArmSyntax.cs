namespace Markwardt.ControlScript;

/// <summary>
/// An arm of a node level `match`; a single node line is a block of one item.
/// </summary>
internal sealed record NodeMatchArmSyntax : SyntaxNode
{
    /// <summary>
    /// The pattern.
    /// </summary>
    public required PatternSyntax Pattern { get; init; }

    /// <summary>
    /// The `if` guard, if any.
    /// </summary>
    public ExpressionSyntax? Guard { get; init; }

    /// <summary>
    /// The nodes of the arm.
    /// </summary>
    public required NodeBlockSyntax Block { get; init; }
}
