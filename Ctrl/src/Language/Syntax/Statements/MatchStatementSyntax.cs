namespace Markwardt.ControlScript;

/// <summary>
/// A `match` statement.
/// </summary>
internal sealed record MatchStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The matched expression.
    /// </summary>
    public required ExpressionSyntax Subject { get; init; }

    /// <summary>
    /// The arms in source order.
    /// </summary>
    public required IReadOnlyList<MatchArmSyntax> Arms { get; init; }
}
