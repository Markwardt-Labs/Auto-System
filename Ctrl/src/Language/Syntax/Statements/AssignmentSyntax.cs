namespace Markwardt.ControlScript;

/// <summary>
/// An assignment statement.
/// </summary>
internal sealed record AssignmentSyntax : StatementSyntax
{
    /// <summary>
    /// The assignment operator.
    /// </summary>
    public required AssignmentOperator Operator { get; init; }

    /// <summary>
    /// The assigned variable, member or index.
    /// </summary>
    public required ExpressionSyntax Target { get; init; }

    /// <summary>
    /// The assigned value. A block value is a `BlockExpressionSyntax`.
    /// </summary>
    public required ExpressionSyntax Value { get; init; }
}
