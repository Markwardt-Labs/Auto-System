namespace Markwardt.ControlScript;

/// <summary>
/// The items of an indented node block.
/// </summary>
internal sealed record NodeBlockSyntax : SyntaxNode
{
    /// <summary>
    /// The items in source order.
    /// </summary>
    public required IReadOnlyList<NodeItemSyntax> Items { get; init; }
}
