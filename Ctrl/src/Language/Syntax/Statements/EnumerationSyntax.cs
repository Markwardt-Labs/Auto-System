namespace Markwardt.ControlScript;

/// <summary>
/// An `enumeration` entity.
/// </summary>
internal sealed record EnumerationSyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The enumeration name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The members in declaration order.
    /// </summary>
    public required IReadOnlyList<EnumerationMemberSyntax> Members { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
