namespace Markwardt.ControlScript;

/// <summary>
/// A list literal.
/// </summary>
internal sealed record ListExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The elements, where a spread element is a `SpreadSyntax`.
    /// </summary>
    public required IReadOnlyList<ExpressionSyntax> Elements { get; init; }
}
