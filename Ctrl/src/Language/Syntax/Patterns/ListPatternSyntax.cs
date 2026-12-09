namespace Markwardt.ControlScript;

/// <summary>
/// A list pattern.
/// </summary>
internal sealed record ListPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The element patterns, where `...rest` is a `RestPatternSyntax`.
    /// </summary>
    public required IReadOnlyList<PatternSyntax> Items { get; init; }
}
