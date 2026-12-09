namespace Markwardt.ControlScript;

/// <summary>
/// A range `A..B` or `A..=B`; either end is missing only inside an index.
/// </summary>
internal sealed record RangeExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The start, or null for an open start.
    /// </summary>
    public ExpressionSyntax? Start { get; init; }

    /// <summary>
    /// The end, or null for an open end.
    /// </summary>
    public ExpressionSyntax? End { get; init; }

    /// <summary>
    /// True for `..=`.
    /// </summary>
    public bool IsInclusive { get; init; }
}
