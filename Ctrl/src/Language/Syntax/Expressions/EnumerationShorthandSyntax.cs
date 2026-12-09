namespace Markwardt.ControlScript;

/// <summary>
/// A `.Member` enumeration shorthand.
/// </summary>
internal sealed record EnumerationShorthandSyntax : ExpressionSyntax
{
    /// <summary>
    /// The member name without the dot.
    /// </summary>
    public required string Name { get; init; }
}
