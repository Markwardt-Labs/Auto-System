namespace Markwardt.ControlScript;

/// <summary>
/// What a reconcile changed in a tree.
/// </summary>
/// <param name="Added">The number of nodes added (a replaced or new subtree counts every node).</param>
/// <param name="Removed">The number of nodes removed.</param>
/// <param name="Updated">The number of kept nodes whose content changed.</param>
/// <param name="Moved">The number of kept nodes that changed position among their siblings.</param>
internal sealed record ScenePatchResult(int Added, int Removed, int Updated, int Moved)
{
    /// <summary>
    /// Gets a value indicating whether the tree changed at all.
    /// </summary>
    public bool HasChanges => Added + Removed + Updated + Moved > 0;
}
