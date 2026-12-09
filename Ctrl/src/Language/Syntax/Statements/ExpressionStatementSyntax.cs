namespace Markwardt.ControlScript;

/// <summary>
/// A statement that evaluates an expression.
/// </summary>
internal sealed record ExpressionStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The expression.
    /// </summary>
    public required ExpressionSyntax Expression { get; init; }
}
