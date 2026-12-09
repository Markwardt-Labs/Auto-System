namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A classic extension method for adding children, because the extension block form mishandles a params array.
/// </summary>
internal static class SceneNodeChildExtensions
{
    /// <summary>
    /// Appends children and returns the node.
    /// </summary>
    /// <param name="node">The parent node.</param>
    /// <param name="children">The children.</param>
    /// <returns>The same node.</returns>
    public static SceneNode Add(this SceneNode node, params SceneNode[] children)
    {
        foreach (SceneNode child in children)
        {
            node.AddChild(child);
        }

        return node;
    }
}
