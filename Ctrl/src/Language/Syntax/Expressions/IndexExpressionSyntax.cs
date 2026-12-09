namespace Markwardt.ControlScript;

/// <summary>
/// Indexing `A[I]` or `A?[I]`.
/// </summary>
internal sealed record IndexExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The indexed value.
    /// </summary>
    public required ExpressionSyntax Target { get; init; }

    /// <summary>
    /// The index.
    /// </summary>
    public required ExpressionSyntax Index { get; init; }

    /// <summary>
    /// True for `?[`.
    /// </summary>
    public bool IsOptional { get; init; }
}
