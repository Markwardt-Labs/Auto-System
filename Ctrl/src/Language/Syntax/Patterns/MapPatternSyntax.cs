namespace Markwardt.ControlScript;

/// <summary>
/// A `Map(...)` pattern.
/// </summary>
internal sealed record MapPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The entries.
    /// </summary>
    public required IReadOnlyList<PatternEntrySyntax> Entries { get; init; }
}
