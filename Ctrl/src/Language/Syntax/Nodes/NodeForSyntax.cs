namespace Markwardt.ControlScript;

/// <summary>
/// A node level `for` with an optional `key`.
/// </summary>
internal sealed record NodeForSyntax : NodeItemSyntax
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
    /// The `key` expression, if any.
    /// </summary>
    public ExpressionSyntax? Key { get; init; }

    /// <summary>
    /// The nodes produced per item.
    /// </summary>
    public required NodeBlockSyntax Block { get; init; }
}
