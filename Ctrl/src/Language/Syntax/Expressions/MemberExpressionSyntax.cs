namespace Markwardt.ControlScript;

/// <summary>
/// Member access `A.B` or `A?.B`.
/// </summary>
internal sealed record MemberExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The receiver.
    /// </summary>
    public required ExpressionSyntax Target { get; init; }

    /// <summary>
    /// The member name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// True for `?.`.
    /// </summary>
    public bool IsOptional { get; init; }
}
