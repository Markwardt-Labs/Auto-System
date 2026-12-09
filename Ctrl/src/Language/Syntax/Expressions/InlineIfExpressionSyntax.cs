namespace Markwardt.ControlScript;

/// <summary>
/// An inline conditional `if A then B else C`.
/// </summary>
internal sealed record InlineIfExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The condition.
    /// </summary>
    public required ExpressionSyntax Condition { get; init; }

    /// <summary>
    /// The value when true.
    /// </summary>
    public required ExpressionSyntax Then { get; init; }

    /// <summary>
    /// The value when false, null when `else` is missing.
    /// </summary>
    public ExpressionSyntax? Else { get; init; }
}
