namespace Markwardt.ControlScript;

/// <summary>
/// A union `A | B`.
/// </summary>
internal sealed record UnionTypeSyntax : TypeSyntax
{
    /// <summary>
    /// The member types, at least two.
    /// </summary>
    public required IReadOnlyList<TypeSyntax> Members { get; init; }
}
