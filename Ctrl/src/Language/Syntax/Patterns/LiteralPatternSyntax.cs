namespace Markwardt.ControlScript;

/// <summary>
/// A literal pattern, including negative numbers and `null`.
/// </summary>
internal sealed record LiteralPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The literal.
    /// </summary>
    public required LiteralSyntax Value { get; init; }
}
