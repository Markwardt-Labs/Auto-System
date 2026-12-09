namespace Markwardt.ControlScript;

/// <summary>
/// A segment made of other segments, in order. A change in any of them changes the group.
/// </summary>
internal class SegmentGroup : ChildSegment
{
    private readonly List<ChildSegment> segments = [];

    /// <inheritdoc />
    public override IReadOnlyList<SceneNode> Nodes
    {
        get
        {
            lock (segments)
            {
                return [.. segments.SelectMany(segment => segment.Nodes)];
            }
        }
    }

    /// <summary>
    /// Appends a segment.
    /// </summary>
    /// <param name="segment">The segment.</param>
    public void Add(ChildSegment segment)
    {
        lock (segments)
        {
            segments.Add(segment);
        }

        segment.Changed = () => Changed?.Invoke();
    }

    /// <summary>
    /// Replaces every segment without announcing the change.
    /// </summary>
    /// <param name="replacement">The new segments.</param>
    protected void Reset(IEnumerable<ChildSegment> replacement)
    {
        lock (segments)
        {
            segments.Clear();
            segments.AddRange(replacement);
        }

        foreach (ChildSegment segment in replacement)
        {
            segment.Changed = () => Changed?.Invoke();
        }
    }
}
