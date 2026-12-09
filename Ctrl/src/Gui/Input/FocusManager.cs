namespace Markwardt.ControlScript;

/// <summary>
/// Computes the keyboard focus order and moves focus.
/// </summary>
internal interface IFocusManager
{
    /// <summary>
    /// Lists the nodes that can take focus with the keyboard, in tab order: nodes with an explicit non-negative <c>TabIndex</c> first in ascending order, then the rest in tree order. Hidden, disabled and unplaced nodes and negative <c>TabIndex</c> values are left out.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <returns>The nodes in tab order.</returns>
    IReadOnlyList<SceneNode> GetFocusOrder(SceneNode root);

    /// <summary>
    /// Finds the node that has focus.
    /// </summary>
    /// <param name="root">The root.</param>
    /// <returns>The focused node, or null.</returns>
    SceneNode? GetFocused(SceneNode root);

    /// <summary>
    /// Moves focus to a node, or clears it, so that exactly that node has the Focused flag.
    /// </summary>
    /// <param name="root">The root.</param>
    /// <param name="node">The node to focus, or null.</param>
    /// <returns>True when the focused node changed.</returns>
    bool SetFocus(SceneNode root, SceneNode? node);

    /// <summary>
    /// Finds the next node in tab order after the current one, wrapping around.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="current">The node that has focus, or null.</param>
    /// <param name="backwards">True for shift-tab.</param>
    /// <returns>The node to focus, or null when nothing can take focus.</returns>
    SceneNode? GetNext(SceneNode root, SceneNode? current, bool backwards = false);
}

/// <inheritdoc />
internal sealed class FocusManager : IFocusManager
{
    /// <inheritdoc />
    public IReadOnlyList<SceneNode> GetFocusOrder(SceneNode root)
    {
        List<SceneNode> candidates = [.. root.Descendants().Where(node => node.IsFocusable && node.Enabled && node.IsReachable && (node.TabIndex ?? 0) >= 0)];
        return [.. candidates
            .Select((node, index) => (node, index))
            .OrderBy(entry => entry.node.TabIndex is null ? 1 : 0)
            .ThenBy(entry => entry.node.TabIndex ?? 0)
            .ThenBy(entry => entry.index)
            .Select(entry => entry.node)];
    }

    /// <inheritdoc />
    public SceneNode? GetFocused(SceneNode root)
        => root.Descendants().FirstOrDefault(node => node.Focused);

    /// <inheritdoc />
    public bool SetFocus(SceneNode root, SceneNode? node)
    {
        bool changed = false;
        foreach (SceneNode candidate in root.Descendants())
        {
            bool wanted = candidate == node;
            if (candidate.Focused != wanted)
            {
                candidate.Focused = wanted;
                changed = true;
            }
        }

        return changed;
    }

    /// <inheritdoc />
    public SceneNode? GetNext(SceneNode root, SceneNode? current, bool backwards = false)
    {
        IReadOnlyList<SceneNode> order = GetFocusOrder(root);
        if (order.Count == 0)
        {
            return null;
        }

        int index = current is null ? -1 : IndexOf(order, current);
        if (index < 0)
        {
            return backwards ? order[^1] : order[0];
        }

        return order[(index + (backwards ? order.Count - 1 : 1)) % order.Count];
    }

    private int IndexOf(IReadOnlyList<SceneNode> order, SceneNode node)
    {
        for (int index = 0; index < order.Count; index++)
        {
            if (order[index] == node)
            {
                return index;
            }
        }

        return -1;
    }
}
