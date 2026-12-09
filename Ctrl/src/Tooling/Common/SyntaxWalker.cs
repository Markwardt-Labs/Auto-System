namespace Markwardt.ControlScript;

/// <summary>
/// Enumerates the children of syntax nodes generically, so tooling can walk a tree without a visitor per node type.
/// </summary>
internal interface ISyntaxWalker
{
    /// <summary>
    /// Gets the direct child nodes of a node, in the order of the properties that hold them.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The child nodes.</returns>
    IReadOnlyList<SyntaxNode> Children(SyntaxNode node);

    /// <summary>
    /// Gets the node and every node below it, parents before children.
    /// </summary>
    /// <param name="node">The root node.</param>
    /// <returns>The nodes.</returns>
    IEnumerable<SyntaxNode> Descendants(SyntaxNode node);
}

/// <inheritdoc />
internal sealed class SyntaxWalker : ISyntaxWalker
{
    private readonly ConcurrentDictionary<Type, PropertyInfo[]> properties = new();

    /// <inheritdoc />
    public IReadOnlyList<SyntaxNode> Children(SyntaxNode node)
    {
        PropertyInfo[] infos = properties.GetOrAdd(node.GetType(), type => [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.Name != nameof(SyntaxNode.Span) && property.GetIndexParameters().Length == 0 && Holds(property.PropertyType))]);
        List<SyntaxNode> children = [];
        foreach (PropertyInfo info in infos)
        {
            switch (info.GetValue(node))
            {
                case SyntaxNode child:
                    children.Add(child);
                    break;
                case IEnumerable<SyntaxNode> sequence:
                    children.AddRange(sequence);
                    break;
            }
        }

        return children;
    }

    /// <inheritdoc />
    public IEnumerable<SyntaxNode> Descendants(SyntaxNode node)
    {
        Stack<SyntaxNode> pending = new();
        pending.Push(node);
        while (pending.Count > 0)
        {
            SyntaxNode current = pending.Pop();
            yield return current;
            IReadOnlyList<SyntaxNode> children = Children(current);
            for (int index = children.Count - 1; index >= 0; index--)
            {
                pending.Push(children[index]);
            }
        }
    }

    private bool Holds(Type type)
        => typeof(SyntaxNode).IsAssignableFrom(type) || (type.IsGenericType && type.GetGenericArguments().Length == 1 && typeof(SyntaxNode).IsAssignableFrom(type.GetGenericArguments()[0]) && typeof(IEnumerable).IsAssignableFrom(type));
}
