namespace Markwardt.ControlScript;

/// <summary>
/// The node names of a window or component instance. A name used in repeated content labels many nodes and forms a node set.
/// </summary>
/// <param name="window">The names of the window that shows this component instance, or <see langword="null" /> for the window itself.</param>
internal sealed class NameScope(NameScope? window = null)
{
    private readonly Dictionary<string, List<SceneNode>> nodes = new(StringComparer.Ordinal);
    private readonly HashSet<string> repeated = new(StringComparer.Ordinal);
    private readonly HashSet<string> reserved = new(StringComparer.Ordinal);
    private readonly Dictionary<SceneNode, List<NameScope>> componentOwners = new(ReferenceEqualityComparer.Instance);
    private readonly object gate = new();
    private NameScope? components;
    private bool isComponentView;

    /// <summary>
    /// Gets every node name registered by the components the window shows, which tests and automation reach as members of the window. Several nodes of one name form a node set, in tree order.
    /// </summary>
    public NameScope Components
    {
        get
        {
            lock (gate)
            {
                return components ??= new() { isComponentView = true };
            }
        }
    }

    /// <summary>
    /// Gets the names in use.
    /// </summary>
    public IReadOnlyList<string> Names
    {
        get
        {
            lock (gate)
            {
                return [.. nodes.Keys];
            }
        }
    }

    /// <summary>
    /// Holds a name for a node that is about to be built, adding a number when the name is taken by a node or held.
    /// </summary>
    /// <param name="name">The wanted name.</param>
    /// <returns>The name to use.</returns>
    public string Reserve(string name)
    {
        lock (gate)
        {
            string unique = name;
            for (int number = 2; reserved.Contains(unique) || (nodes.TryGetValue(unique, out List<SceneNode>? list) && list.Count > 0); number++)
            {
                unique = name + number.ToString(CultureInfo.InvariantCulture);
            }

            reserved.Add(unique);
            return unique;
        }
    }

    /// <summary>
    /// Gives up a held name.
    /// </summary>
    /// <param name="name">The name.</param>
    public void Release(string name)
    {
        lock (gate)
        {
            reserved.Remove(name);
        }
    }

    /// <summary>
    /// Registers a node under a name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="node">The node.</param>
    /// <param name="isRepeated">Whether the node is inside repeated content.</param>
    public void Register(string name, SceneNode node, bool isRepeated)
    {
        lock (gate)
        {
            if (!nodes.TryGetValue(name, out List<SceneNode>? list))
            {
                list = [];
                nodes[name] = list;
            }

            list.Add(node);
            if (isRepeated)
            {
                repeated.Add(name);
            }
        }

        window?.Track(this, name, node, isRepeated);
    }

    /// <summary>
    /// Determines whether a name has ever been registered here, even if no node has it now.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when the name belongs to this window or component.</returns>
    public bool Has(string name)
    {
        lock (gate)
        {
            return nodes.ContainsKey(name);
        }
    }

    /// <summary>
    /// Declares that a name labels repeated content, before any node exists.
    /// </summary>
    /// <param name="name">The name.</param>
    public void MarkRepeated(string name)
    {
        lock (gate)
        {
            repeated.Add(name);
        }
    }

    /// <summary>
    /// Forgets the names of nodes that were removed.
    /// </summary>
    /// <param name="removed">The removed nodes and their descendants.</param>
    public void Unregister(IEnumerable<SceneNode> removed)
    {
        HashSet<SceneNode> set = new(removed, ReferenceEqualityComparer.Instance);
        HashSet<NameScope> owners = [];
        NameScope? view;
        lock (gate)
        {
            foreach (List<SceneNode> list in nodes.Values)
            {
                list.RemoveAll(set.Contains);
            }

            foreach (SceneNode node in set)
            {
                if (componentOwners.Remove(node, out List<NameScope>? found))
                {
                    owners.UnionWith(found);
                }
            }

            view = components;
        }

        foreach (NameScope owner in owners)
        {
            owner.Unregister(set);
        }

        view?.Unregister(set);
    }

    /// <summary>
    /// Finds the nodes of a name in registration order.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The nodes, empty when the name is unknown.</returns>
    public IReadOnlyList<SceneNode> Find(string name)
    {
        lock (gate)
        {
            if (!nodes.TryGetValue(name, out List<SceneNode>? list))
            {
                return [];
            }

            return isComponentView ? [.. list.Distinct().Order(Comparer<SceneNode>.Create(CompareTreeOrder))] : [.. list];
        }
    }

    /// <summary>
    /// Determines whether a name labels repeated content, so it is a node set.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for a node set.</returns>
    public bool IsRepeated(string name)
    {
        lock (gate)
        {
            return repeated.Contains(name) || (isComponentView && nodes.TryGetValue(name, out List<SceneNode>? list) && list.Distinct().Skip(1).Any());
        }
    }

    private int CompareTreeOrder(SceneNode left, SceneNode right)
    {
        List<int> first = TreePosition(left);
        List<int> second = TreePosition(right);
        for (int index = 0; index < Math.Min(first.Count, second.Count); index++)
        {
            if (first[index] != second[index])
            {
                return first[index].CompareTo(second[index]);
            }
        }

        return first.Count.CompareTo(second.Count);
    }

    private List<int> TreePosition(SceneNode node)
    {
        List<int> position = [];
        for (SceneNode current = node; current.Parent is { } parent; current = parent)
        {
            position.Insert(0, parent.Children.ToList().IndexOf(current));
        }

        return position;
    }

    private void Track(NameScope owner, string name, SceneNode node, bool isRepeated)
    {
        lock (gate)
        {
            if (!componentOwners.TryGetValue(node, out List<NameScope>? owners))
            {
                owners = [];
                componentOwners[node] = owners;
            }

            owners.Add(owner);
        }

        Components.Register(name, node, isRepeated);
    }
}
