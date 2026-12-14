namespace Markwardt.ControlScript;

/// <summary>
/// The segment of one component: the nodes of its body. The type styles declared for the component apply to every root it has, including those an <c>if</c>, <c>for</c> or <c>match</c> adds later.
/// </summary>
/// <param name="styles">The type styles.</param>
internal sealed class ComponentSegment(IReadOnlyList<SceneStyle> styles) : SegmentGroup
{
    private readonly ConditionalWeakTable<SceneNode, object> styled = new();

    /// <inheritdoc />
    public override IReadOnlyList<SceneNode> Nodes
    {
        get
        {
            IReadOnlyList<SceneNode> nodes = base.Nodes;
            if (styles.Count > 0)
            {
                lock (styled)
                {
                    // A root that is seen for the first time is not in the scene yet, so it can still be changed here.
                    foreach (SceneNode node in nodes)
                    {
                        if (styled.TryAdd(node, node))
                        {
                            foreach (SceneStyle style in styles)
                            {
                                node.LocalStyles.Add(style);
                            }
                        }
                    }
                }
            }

            return nodes;
        }
    }
}
