namespace Markwardt.ControlScript;

/// <summary>
/// An entry of a map or record pattern.
/// </summary>
internal sealed record PatternEntrySyntax : SyntaxNode
{
    /// <summary>
    /// The key, field name, or rest name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The pattern after the colon, or null for the bare `name` shorthand and for a rest entry.
    /// </summary>
    public PatternSyntax? Pattern { get; init; }

    /// <summary>
    /// True for a `...name` entry.
    /// </summary>
    public bool IsRest { get; init; }
}
