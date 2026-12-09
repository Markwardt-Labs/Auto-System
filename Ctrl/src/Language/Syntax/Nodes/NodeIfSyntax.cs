namespace Markwardt.ControlScript;

/// <summary>
/// A node level `if` with its `else if` and `else` branches.
/// </summary>
internal sealed record NodeIfSyntax : NodeItemSyntax
{
    /// <summary>
    /// The `if` branch followed by the `else if` branches.
    /// </summary>
    public required IReadOnlyList<NodeBranchSyntax> Branches { get; init; }

    /// <summary>
    /// The `else` block, if any.
    /// </summary>
    public NodeBlockSyntax? ElseBlock { get; init; }
}
