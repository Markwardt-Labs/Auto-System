namespace Markwardt.ControlScript;

/// <summary>
/// A `try` statement.
/// </summary>
internal sealed record TryStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The protected block.
    /// </summary>
    public required BodySyntax Body { get; init; }

    /// <summary>
    /// The `catch` clause, if any.
    /// </summary>
    public CatchClauseSyntax? Catch { get; init; }

    /// <summary>
    /// The `finally` block, if any.
    /// </summary>
    public BodySyntax? Finally { get; init; }
}
