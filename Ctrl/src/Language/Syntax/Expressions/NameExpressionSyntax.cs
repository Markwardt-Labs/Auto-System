namespace Markwardt.ControlScript;

/// <summary>
/// A reference to a name.
/// </summary>
internal sealed record NameExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The name.
    /// </summary>
    public required string Name { get; init; }
}
