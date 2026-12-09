namespace Markwardt.ControlScript;

/// <summary>
/// A call `F(args)` or `F?.(args)`.
/// </summary>
internal sealed record CallExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The called value.
    /// </summary>
    public required ExpressionSyntax Callee { get; init; }

    /// <summary>
    /// The arguments.
    /// </summary>
    public required IReadOnlyList<ArgumentSyntax> Arguments { get; init; }

    /// <summary>
    /// True for `?.(`.
    /// </summary>
    public bool IsOptional { get; init; }
}
