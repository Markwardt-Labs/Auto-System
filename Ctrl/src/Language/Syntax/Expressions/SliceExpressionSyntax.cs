namespace Markwardt.ControlScript;

/// <summary>
/// Slicing `A[1..3]` or `A?[1..3]`.
/// </summary>
internal sealed record SliceExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The sliced value.
    /// </summary>
    public required ExpressionSyntax Target { get; init; }

    /// <summary>
    /// The range, whose ends may be open.
    /// </summary>
    public required RangeExpressionSyntax Range { get; init; }

    /// <summary>
    /// True for `?[`.
    /// </summary>
    public bool IsOptional { get; init; }
}
