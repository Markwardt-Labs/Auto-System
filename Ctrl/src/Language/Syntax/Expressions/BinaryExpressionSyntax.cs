namespace Markwardt.ControlScript;

/// <summary>
/// A binary operator expression.
/// </summary>
internal sealed record BinaryExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The operator.
    /// </summary>
    public required BinaryOperator Operator { get; init; }

    /// <summary>
    /// The left operand.
    /// </summary>
    public required ExpressionSyntax Left { get; init; }

    /// <summary>
    /// The right operand.
    /// </summary>
    public required ExpressionSyntax Right { get; init; }
}
