namespace Markwardt.ControlScript;

/// <summary>
/// A plain description of one node for inspection output, independent of how it is printed (outline or JSON).
/// </summary>
internal sealed record InspectNode
{
    /// <summary>
    /// Gets the widget kind name.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the node name, or null.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the primary text, with secrets masked, or null.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// Gets the border box in window coordinates, or null for a node that is hidden or was not placed.
    /// </summary>
    public SceneRect? Bounds { get; init; }

    /// <summary>
    /// Gets the properties that matter, as display strings in a stable order.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Properties { get; init; } = [];

    /// <summary>
    /// Gets the state flags that are set (<c>focused</c>, <c>hovered</c>, <c>pressed</c>, <c>selected</c>, <c>disabled</c>, <c>hidden</c>).
    /// </summary>
    public IReadOnlyList<string> Flags { get; init; } = [];

    /// <summary>
    /// Gets the described children.
    /// </summary>
    public IReadOnlyList<InspectNode> Children { get; init; } = [];

    /// <summary>
    /// Gets the part states that author-written blocks currently apply (<c>Thumb:Hover</c>), empty for most nodes.
    /// </summary>
    public IReadOnlyList<string> PartStates { get; init; } = [];
}
