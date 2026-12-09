namespace Markwardt.ControlScript;

/// <summary>
/// What a style amounts to once its bases are applied.
/// </summary>
internal sealed record StyleFacts
{
    /// <summary>
    /// Gets what the style is limited to, or null when any widget may use it.
    /// </summary>
    public StyleRestriction? Restriction { get; init; }

    /// <summary>
    /// Gets the names of the parts the style and its bases style.
    /// </summary>
    public IReadOnlyList<string> Parts { get; init; } = [];
}
