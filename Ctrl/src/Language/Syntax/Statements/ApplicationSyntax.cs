namespace Markwardt.ControlScript;

/// <summary>
/// The `application` entity with its metadata properties.
/// </summary>
internal sealed record ApplicationSyntax : StatementSyntax
{
    /// <summary>
    /// The properties, one per line.
    /// </summary>
    public required IReadOnlyList<PropertyItemSyntax> Properties { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
