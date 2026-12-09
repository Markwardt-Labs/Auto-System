namespace Markwardt.ControlScript;

/// <summary>
/// An `is Type` pattern.
/// </summary>
internal sealed record TypePatternSyntax : PatternSyntax
{
    /// <summary>
    /// The tested type, a union for `is A | B`.
    /// </summary>
    public required TypeSyntax Type { get; init; }
}
