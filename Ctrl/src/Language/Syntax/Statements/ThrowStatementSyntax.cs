namespace Markwardt.ControlScript;

/// <summary>
/// A `throw` statement.
/// </summary>
internal sealed record ThrowStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The thrown expression.
    /// </summary>
    public required ExpressionSyntax Value { get; init; }
}
