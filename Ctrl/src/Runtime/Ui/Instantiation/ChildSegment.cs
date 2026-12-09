namespace Markwardt.ControlScript;

/// <summary>
/// A run of sibling nodes produced by one item of a node body: a node, a component, a branch of an <c>if</c>, the items of a <c>for</c>. Dynamic segments change their nodes and say so.
/// </summary>
internal abstract class ChildSegment
{
    /// <summary>
    /// Gets or sets the callback invoked after <see cref="Nodes"/> changed.
    /// </summary>
    public Action? Changed { get; set; }

    /// <summary>
    /// Gets the nodes of the segment in order.
    /// </summary>
    public abstract IReadOnlyList<SceneNode> Nodes { get; }
}
