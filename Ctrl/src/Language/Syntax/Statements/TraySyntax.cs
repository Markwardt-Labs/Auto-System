namespace Markwardt.ControlScript;

/// <summary>
/// A `tray` entity.
/// </summary>
internal sealed record TraySyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The tray name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The body items.
    /// </summary>
    public required IReadOnlyList<NodeItemSyntax> Items { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
