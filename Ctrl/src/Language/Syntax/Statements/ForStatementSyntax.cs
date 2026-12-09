namespace Markwardt.ControlScript;

/// <summary>
/// A `for` loop.
/// </summary>
internal sealed record ForStatementSyntax : StatementSyntax
{
    /// <summary>
    /// The loop variable pattern.
    /// </summary>
    public required PatternSyntax Pattern { get; init; }

    /// <summary>
    /// The iterated expression.
    /// </summary>
    public required ExpressionSyntax Iterable { get; init; }

    /// <summary>
    /// The loop body.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
