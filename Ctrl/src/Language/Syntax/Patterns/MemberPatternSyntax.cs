namespace Markwardt.ControlScript;

/// <summary>
/// A qualified member such as `Page.Overview`.
/// </summary>
internal sealed record MemberPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The dotted path.
    /// </summary>
    public required string Path { get; init; }
}
