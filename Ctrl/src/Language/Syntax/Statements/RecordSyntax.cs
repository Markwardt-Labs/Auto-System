namespace Markwardt.ControlScript;

/// <summary>
/// A `record` entity.
/// </summary>
internal sealed record RecordSyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The record name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The fields in declaration order.
    /// </summary>
    public required IReadOnlyList<RecordFieldSyntax> Fields { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
