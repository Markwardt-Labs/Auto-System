namespace Markwardt.ControlScript;

/// <summary>
/// A `return` statement.
/// </summary>
internal sealed record ReturnStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The returned expression, if any.
    /// </summary>
    public ExpressionSyntax? Value { get; init; }
}
