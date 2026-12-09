namespace Markwardt.ControlScript;

/// <summary>
/// One arm of a `match` statement.
/// </summary>
internal sealed record MatchArmSyntax : SyntaxNode
{
    /// <summary>
    /// The pattern, an `AlternativesPatternSyntax` when alternatives are written.
    /// </summary>
    public required PatternSyntax Pattern { get; init; }

    /// <summary>
    /// The `if` guard, if any.
    /// </summary>
    public ExpressionSyntax? Guard { get; init; }

    /// <summary>
    /// The arm body.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
