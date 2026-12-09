namespace Markwardt.ControlScript;

/// <summary>
/// Finds nodes of a scene by name, displayed text, path or predicate, the way tests and <c>ctrl input</c> address them.
/// </summary>
internal interface ISceneQuery
{
    /// <summary>
    /// Finds the first node with a name, in tree order.
    /// </summary>
    /// <param name="root">The root to search.</param>
    /// <param name="name">The node name.</param>
    /// <returns>The node, or null.</returns>
    SceneNode? FindByName(SceneNode root, string name);

    /// <summary>
    /// Finds every node with a name, which is how a name used in repeated content labels many instances.
    /// </summary>
    /// <param name="root">The root to search.</param>
    /// <param name="name">The node name.</param>
    /// <returns>The nodes in tree order.</returns>
    IReadOnlyList<SceneNode> FindAllByName(SceneNode root, string name);

    /// <summary>
    /// Finds the first node showing a text: an exact match of the node text, an input value or a placeholder, else a node whose text contains it.
    /// </summary>
    /// <param name="root">The root to search.</param>
    /// <param name="text">The displayed text.</param>
    /// <returns>The node, or null.</returns>
    SceneNode? FindText(SceneNode root, string text);

    /// <summary>
    /// Finds every node matching a predicate.
    /// </summary>
    /// <param name="root">The root to search.</param>
    /// <param name="predicate">The test.</param>
    /// <returns>The nodes in tree order.</returns>
    IReadOnlyList<SceneNode> FindAll(SceneNode root, Func<SceneNode, bool> predicate);

    /// <summary>
    /// Builds the path of a node from the root, such as <c>Window/Column[0]/Button[2]</c>, with the child index among all siblings.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The path.</returns>
    string GetPath(SceneNode node);

    /// <summary>
    /// Finds the node a path built by <see cref="GetPath" /> names.
    /// </summary>
    /// <param name="root">The root the path starts at.</param>
    /// <param name="path">The path.</param>
    /// <returns>The node, or null when the path does not resolve.</returns>
    SceneNode? FindByPath(SceneNode root, string path);
}

/// <inheritdoc />
internal sealed class SceneQuery : ISceneQuery
{
    /// <inheritdoc />
    public SceneNode? FindByName(SceneNode root, string name)
        => root.Descendants().FirstOrDefault(node => node.Name == name);

    /// <inheritdoc />
    public IReadOnlyList<SceneNode> FindAllByName(SceneNode root, string name)
        => FindAll(root, node => node.Name == name);

    /// <inheritdoc />
    public SceneNode? FindText(SceneNode root, string text)
    {
        SceneNode[] nodes = [.. root.Descendants()];
        return nodes.FirstOrDefault(node => Displayed(node).Any(candidate => candidate == text))
            ?? nodes.FirstOrDefault(node => Displayed(node).Any(candidate => candidate.Contains(text, StringComparison.Ordinal)));
    }

    /// <inheritdoc />
    public IReadOnlyList<SceneNode> FindAll(SceneNode root, Func<SceneNode, bool> predicate)
        => [.. root.Descendants().Where(predicate)];

    /// <inheritdoc />
    public string GetPath(SceneNode node)
    {
        List<string> parts = [];
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            string part = current.Kind.ToString();
            if (current.Parent is not null)
            {
                part += "[" + current.Parent.Children.ToList().IndexOf(current) + "]";
            }

            parts.Add(part);
        }

        parts.Reverse();
        return string.Join('/', parts);
    }

    /// <inheritdoc />
    public SceneNode? FindByPath(SceneNode root, string path)
    {
        string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts[0] != root.Kind.ToString())
        {
            return null;
        }

        SceneNode? current = root;
        foreach (string part in parts.Skip(1))
        {
            int open = part.IndexOf('[', StringComparison.Ordinal);
            if (open < 0 || !part.EndsWith(']') || !int.TryParse(part.AsSpan(open + 1, part.Length - open - 2), out int index) || current is null || index < 0 || index >= current.Children.Count)
            {
                return null;
            }

            SceneNode child = current.Children[index];
            current = child.Kind.ToString() == part[..open] ? child : null;
        }

        return current;
    }

    private IEnumerable<string> Displayed(SceneNode node)
    {
        if (node.Text is not null && !node.Properties.Get("Secret", false))
        {
            yield return node.Text;
        }

        if (!node.Properties.Get("Secret", false) && node.Properties.Get("Value", (string?)null) is string value)
        {
            yield return value;
        }

        if (node.Properties.Get("Placeholder", (string?)null) is string placeholder)
        {
            yield return placeholder;
        }
    }
}
