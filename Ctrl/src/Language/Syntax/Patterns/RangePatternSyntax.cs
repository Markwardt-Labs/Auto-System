namespace Markwardt.ControlScript;

/// <summary>
/// A numeric range pattern, open at one end at most.
/// </summary>
internal sealed record RangePatternSyntax : PatternSyntax
{
    /// <summary>
    /// The lower bound, or null when open.
    /// </summary>
    public LiteralSyntax? Start { get; init; }

    /// <summary>
    /// The upper bound, or null when open.
    /// </summary>
    public LiteralSyntax? End { get; init; }

    /// <summary>
    /// True for `..=`.
    /// </summary>
    public bool IsInclusive { get; init; }
}
