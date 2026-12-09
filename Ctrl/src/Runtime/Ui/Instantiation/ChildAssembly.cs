namespace Markwardt.ControlScript;

/// <summary>
/// The children of one scene node: it concatenates the segments of the node's body and keeps the node's child list equal to them, moving nodes instead of recreating them so identity, focus and scroll offsets survive.
/// Until the window is attached the child list is set at once, afterwards the change travels to the UI thread as an update.
/// </summary>
internal sealed class ChildAssembly : SegmentGroup
{
    /// <summary>
    /// Creates an assembly and starts keeping the parent's children in sync.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="parent">The node whose children these are.</param>
    public ChildAssembly(IWindowInstance window, SceneNode parent)
    {
        this.window = window;
        this.parent = parent;
        Changed = Publish;
    }

    private readonly IWindowInstance window;
    private readonly SceneNode parent;

    /// <summary>
    /// Sets the children of a node to a list, keeping the nodes that stay and moving the ones that change position.
    /// </summary>
    /// <param name="target">The node.</param>
    /// <param name="desired">The wanted children in order.</param>
    public void Sync(SceneNode target, IReadOnlyList<SceneNode> desired)
    {
        HashSet<SceneNode> wanted = new(desired, ReferenceEqualityComparer.Instance);
        foreach (SceneNode stale in target.Children.Where(child => !wanted.Contains(child)).ToArray())
        {
            target.RemoveChild(stale);
        }

        for (int index = 0; index < desired.Count; index++)
        {
            SceneNode node = desired[index];
            if (index < target.Children.Count && ReferenceEquals(target.Children[index], node))
            {
                continue;
            }

            if (ReferenceEquals(node.Parent, target))
            {
                target.MoveChild(node, index);
            }
            else
            {
                node.Parent?.RemoveChild(node);
                target.InsertChild(index, node);
            }
        }
    }

    /// <summary>
    /// Applies the current segments to the parent at once, for the initial build.
    /// </summary>
    public void Commit()
        => Sync(parent, Nodes);

    private void Publish()
    {
        IReadOnlyList<SceneNode> desired = Nodes;
        window.Updates.Post(() => Sync(parent, desired));
    }
}
