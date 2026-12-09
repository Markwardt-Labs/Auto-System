namespace Markwardt.ControlScript;

/// <summary>
/// The segment of an <c>if</c> or <c>match</c>: shows the content of one branch, and replaces it, disposing the old one, when another branch is chosen.
/// </summary>
/// <param name="window">The window.</param>
/// <param name="lifetime">The lifetime that owns the segment; each branch gets a child lifetime.</param>
internal sealed class SwitchSegment(IWindowInstance window, BuildLifetime lifetime) : SegmentGroup
{
    private BuildLifetime? current;

    /// <summary>
    /// Gets the index of the branch shown, or -1 when none is.
    /// </summary>
    public int Branch { get; private set; } = -1;

    /// <summary>
    /// Replaces the shown branch.
    /// </summary>
    /// <param name="branch">The index of the new branch, or -1 for none.</param>
    /// <param name="content">Builds the content in a fresh lifetime, or <see langword="null" /> to show nothing.</param>
    public void Show(int branch, Func<BuildLifetime, ChildSegment>? content)
    {
        BuildLifetime? old = current;
        BuildLifetime next = new(window);
        lifetime.Add(next);
        current = next;
        Branch = branch;
        Reset(content is null ? [] : [content(next)]);
        if (old is not null)
        {
            old.Dispose();
            lifetime.Remove(old);
        }

        Changed?.Invoke();
    }
}
