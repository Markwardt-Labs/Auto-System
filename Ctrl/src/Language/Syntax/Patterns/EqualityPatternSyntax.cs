namespace Markwardt.ControlScript;

/// <summary>
/// A `== expression` pattern.
/// </summary>
internal sealed record EqualityPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The compared expression.
    /// </summary>
    public required ExpressionSyntax Value { get; init; }
}
