namespace Markwardt.ControlScript;

/// <summary>
/// A `Name: expression` property.
/// </summary>
internal sealed record PropertyItemSyntax : NodeItemSyntax
{
    /// <summary>
    /// The property name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The bound expression.
    /// </summary>
    public required ExpressionSyntax Value { get; init; }
}
