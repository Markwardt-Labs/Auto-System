namespace Markwardt.ControlScript;

/// <summary>
/// A `...expression` spread element or argument.
/// </summary>
internal sealed record SpreadSyntax : ExpressionSyntax
{
    /// <summary>
    /// The spread expression.
    /// </summary>
    public required ExpressionSyntax Operand { get; init; }
}
