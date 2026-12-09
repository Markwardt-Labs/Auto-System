namespace Markwardt.ControlScript;

/// <summary>
/// The root of a source parsed as a list of node body items.
/// </summary>
internal sealed record NodeListSyntax : RootSyntax
{
    /// <summary>
    /// The items in source order.
    /// </summary>
    public required IReadOnlyList<NodeItemSyntax> Items { get; init; }
}
