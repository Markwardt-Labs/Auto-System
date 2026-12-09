namespace Markwardt.ControlScript;

/// <summary>
/// A part block of a style, a part name alone on a line with its properties and state blocks below it.
/// </summary>
internal sealed record PartBlockSyntax : NodeItemSyntax
{
    /// <summary>
    /// The part name such as `Track` or `Thumb`.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The properties and state blocks applied to the part.
    /// </summary>
    public required IReadOnlyList<NodeItemSyntax> Items { get; init; }
}
