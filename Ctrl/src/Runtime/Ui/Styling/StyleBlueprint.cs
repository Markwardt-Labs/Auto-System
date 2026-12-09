namespace Markwardt.ControlScript;

/// <summary>
/// A style with its bases merged beneath its own items: what it is tied to and its properties in the order they apply.
/// </summary>
internal sealed record StyleBlueprint
{
    /// <summary>
    /// Gets the widget or component the style is limited to, written with <c>for</c> or inherited from a base, or <see langword="null" />.
    /// </summary>
    public required SceneStyleTarget? Target { get; init; }

    /// <summary>
    /// Gets the properties, weakest first, with one entry for each state, part and property name.
    /// </summary>
    public required IReadOnlyList<StyleRule> Rules { get; init; }
}
