namespace Markwardt.ControlScript;

/// <summary>
/// Alternatives `A | B`.
/// </summary>
internal sealed record AlternativesPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The alternatives, at least two.
    /// </summary>
    public required IReadOnlyList<PatternSyntax> Alternatives { get; init; }
}
