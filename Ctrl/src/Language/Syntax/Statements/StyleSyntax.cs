namespace Markwardt.ControlScript;

/// <summary>
/// A `style` entity.
/// </summary>
internal sealed record StyleSyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The style name, or null for an anonymous type style (`style for Button`).
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The widget or component name after `for`, or null when the style is not tied to a kind. A qualified name is its dotted text (`Kit.Card`), written with dots that touch both names.
    /// </summary>
    public string? ForWidget { get; init; }

    /// <summary>
    /// The base styles after `extends`, in source order, which is the order they are applied in.
    /// </summary>
    public IReadOnlyList<QualifiedNameSyntax> Extends { get; init; } = [];

    /// <summary>
    /// The properties, state blocks and part blocks. Empty only for a style that has bases and no body.
    /// </summary>
    public required IReadOnlyList<NodeItemSyntax> Items { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
