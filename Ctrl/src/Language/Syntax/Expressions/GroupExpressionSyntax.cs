namespace Markwardt.ControlScript;

/// <summary>
/// A parenthesized expression.
/// </summary>
internal sealed record GroupExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The inner expression.
    /// </summary>
    public required ExpressionSyntax Inner { get; init; }
}
