namespace Markwardt.ControlScript;

/// <summary>
/// A `slot` line of a node body: without items it is a placeholder of the component being declared, and with items it fills a slot of the component whose usage it is in.
/// </summary>
internal sealed record SlotSyntax : NodeItemSyntax
{
    /// <summary>
    /// The slot name, or null for the unnamed slot. When written, its token is the one after `slot`.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The items of the indented block that fills the slot, or empty for a placeholder.
    /// </summary>
    public IReadOnlyList<NodeItemSyntax> Items { get; init; } = [];
}
