namespace Markwardt.ControlScript;

/// <summary>
/// The base of every node of the syntax tree. Nodes are immutable records and are matched with pattern matching.
/// </summary>
internal abstract record SyntaxNode
{
    /// <summary>
    /// The source range the node covers, from its first to its last token.
    /// </summary>
    public required SourceSpan Span { get; init; }
}
