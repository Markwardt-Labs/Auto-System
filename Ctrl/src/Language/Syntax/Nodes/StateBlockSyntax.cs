namespace Markwardt.ControlScript;

/// <summary>
/// A style state block such as `Hover`.
/// </summary>
internal sealed record StateBlockSyntax : NodeItemSyntax
{
    /// <summary>
    /// The state.
    /// </summary>
    public required VisualState State { get; init; }

    /// <summary>
    /// The properties applied in the state.
    /// </summary>
    public required IReadOnlyList<PropertyItemSyntax> Properties { get; init; }
}
