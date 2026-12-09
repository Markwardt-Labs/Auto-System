namespace Markwardt.ControlScript;

/// <summary>
/// The segment of one element: it shows the built nodes while every binding of the element works and an error placeholder, with the message and the source location, while one fails.
/// The built nodes stay alive behind the placeholder, so the element comes back as it was when the failing binding evaluates again without an error.
/// </summary>
/// <param name="key">The key of the element, which the placeholder takes.</param>
/// <param name="lifetime">The lifetime that owns the placeholders.</param>
/// <param name="updates">The queue that carries the change of nodes to the UI thread.</param>
internal sealed class NodeGuard(string key, BuildLifetime lifetime, ISceneUpdateQueue updates) : ChildSegment
{
    private readonly Dictionary<object, (string Description, SourceSpan Location)> failures = new(ReferenceEqualityComparer.Instance);
    private readonly Lock gate = new();
    private ChildSegment? inner;
    private SceneNode? placeholder;

    /// <summary>
    /// Gets whether the placeholder is shown.
    /// </summary>
    public bool IsFailed
    {
        get
        {
            lock (gate)
            {
                return failures.Count > 0;
            }
        }
    }

    /// <inheritdoc />
    public override IReadOnlyList<SceneNode> Nodes
    {
        get
        {
            lock (gate)
            {
                return placeholder is not null && failures.Count > 0 ? [placeholder] : inner?.Nodes ?? [];
            }
        }
    }

    /// <summary>
    /// Sets the segment that holds the built nodes.
    /// </summary>
    /// <param name="segment">The segment.</param>
    public void Attach(ChildSegment segment)
    {
        lock (gate)
        {
            inner = segment;
        }

        segment.Changed = () => Changed?.Invoke();
    }

    /// <summary>
    /// Shows the placeholder for a failure, or updates the one shown.
    /// </summary>
    /// <param name="source">What failed, which <see cref="Recover(object)"/> names again when it works.</param>
    /// <param name="description">What failed and why.</param>
    /// <param name="location">Where in the source it failed.</param>
    public void Fail(object source, string description, SourceSpan location)
    {
        lock (gate)
        {
            failures[source] = (description, location);
            Rebuild();
        }

        Announce();
    }

    /// <summary>
    /// Takes back the failure of a source that works again; the placeholder goes when no failure is left.
    /// </summary>
    /// <param name="source">What failed before.</param>
    public void Recover(object source)
    {
        lock (gate)
        {
            if (!failures.Remove(source))
            {
                return;
            }

            Rebuild();
        }

        Announce();
    }

    private void Rebuild()
    {
        if (failures.Count == 0)
        {
            return;
        }

        (string description, SourceSpan location) = failures.Values.First();
        string more = failures.Count > 1 ? $" (and {failures.Count - 1} more)" : string.Empty;
        placeholder = new SceneNode(key, SceneWidgetKind.Text) { Text = $"! {description} ({location}){more}", Name = "Error" };
        placeholder.Properties.Set("Color", SceneColor.Parse("#e5484d"));
        lifetime.Track(placeholder);
    }

    private void Announce()
        => updates.Post(() => Changed?.Invoke());
}
