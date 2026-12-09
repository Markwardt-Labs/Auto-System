namespace Markwardt.ControlScript;

/// <summary>
/// An indented block used as the value of a declaration or assignment; its value is its last expression.
/// </summary>
internal sealed record BlockExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The statements of the block.
    /// </summary>
    public required IReadOnlyList<StatementSyntax> Statements { get; init; }
}
