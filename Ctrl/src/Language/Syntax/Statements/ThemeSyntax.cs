namespace Markwardt.ControlScript;

/// <summary>
/// A `theme` entity.
/// </summary>
internal sealed record ThemeSyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The theme name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The extended theme name, if written. A qualified name is its dotted text (`Kit.Ocean`), written with dots that touch both names.
    /// </summary>
    public string? Extends { get; init; }

    /// <summary>
    /// The token properties, including loaded fonts.
    /// </summary>
    public required IReadOnlyList<PropertyItemSyntax> Properties { get; init; }

    /// <summary>
    /// The styles declared in the body, in source order.
    /// </summary>
    public IReadOnlyList<StyleSyntax> Styles { get; init; } = [];

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
