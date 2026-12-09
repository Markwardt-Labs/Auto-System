namespace Markwardt.ControlScript;

/// <summary>
/// A member of an enumeration.
/// </summary>
internal sealed record EnumerationMemberSyntax : SyntaxNode
{
    /// <summary>
    /// The member name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The explicit value: an integer, float or string literal.
    /// </summary>
    public LiteralSyntax? Value { get; init; }

    /// <summary>
    /// The doc comment lines attached to the member.
    /// </summary>
    public string? Documentation { get; init; }
}
