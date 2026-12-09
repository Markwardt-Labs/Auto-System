namespace Markwardt.ControlScript;

/// <summary>
/// The sources an observer read, with the version each had at the time.
/// </summary>
internal sealed class DependencySet
{
    private Dictionary<IReactiveSource, long> versions = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Gets the sources.
    /// </summary>
    public IEnumerable<IReactiveSource> Sources => versions.Keys;

    /// <summary>
    /// Tells whether any source has a different version than when it was read, bringing derived sources up to date first.
    /// </summary>
    /// <returns>Whether something changed.</returns>
    public bool HasChanged()
    {
        foreach (KeyValuePair<IReactiveSource, long> entry in versions)
        {
            entry.Key.Refresh();
            if (entry.Key.Version != entry.Value)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Accepts the current version of every source and lists the ones that had moved.
    /// </summary>
    /// <returns>The names of the sources that had changed.</returns>
    public IReadOnlyList<string> Rebase()
    {
        List<string> moved = [];
        foreach (KeyValuePair<IReactiveSource, long> entry in versions.ToList())
        {
            entry.Key.Refresh();
            if (entry.Key.Version != entry.Value)
            {
                moved.Add(entry.Key.Name);
                versions[entry.Key] = entry.Key.Version;
            }
        }

        return moved;
    }

    /// <summary>
    /// Replaces the sources, moving the subscription of an observer from the old ones to the new ones.
    /// </summary>
    /// <param name="next">The new sources with their versions.</param>
    /// <param name="observer">The subscribed observer, or <see langword="null" /> when nothing is subscribed.</param>
    public void Replace(Dictionary<IReactiveSource, long> next, IReactiveObserver? observer)
    {
        if (observer is not null)
        {
            foreach (IReactiveSource added in next.Keys.Where(source => !versions.ContainsKey(source)))
            {
                added.AddObserver(observer);
            }

            foreach (IReactiveSource removed in versions.Keys.Where(source => !next.ContainsKey(source)))
            {
                removed.RemoveObserver(observer);
            }
        }

        versions = new Dictionary<IReactiveSource, long>(next, ReferenceEqualityComparer.Instance);
    }

    /// <summary>
    /// Subscribes an observer to every source.
    /// </summary>
    /// <param name="observer">The observer.</param>
    public void Subscribe(IReactiveObserver observer)
    {
        foreach (IReactiveSource source in versions.Keys)
        {
            source.AddObserver(observer);
        }
    }

    /// <summary>
    /// Unsubscribes an observer from every source.
    /// </summary>
    /// <param name="observer">The observer.</param>
    public void Unsubscribe(IReactiveObserver observer)
    {
        foreach (IReactiveSource source in versions.Keys)
        {
            source.RemoveObserver(observer);
        }
    }
}
