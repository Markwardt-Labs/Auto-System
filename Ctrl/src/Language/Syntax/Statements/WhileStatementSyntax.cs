namespace Markwardt.ControlScript;

/// <summary>
/// A `while` loop.
/// </summary>
internal sealed record WhileStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The loop condition.
    /// </summary>
    public required ExpressionSyntax Condition { get; init; }

    /// <summary>
    /// The loop body.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
