namespace Markwardt.ControlScript;

/// <summary>
/// A prefix `-` or `!` expression.
/// </summary>
internal sealed record UnaryExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The operator.
    /// </summary>
    public required UnaryOperator Operator { get; init; }

    /// <summary>
    /// The operand.
    /// </summary>
    public required ExpressionSyntax Operand { get; init; }
}
