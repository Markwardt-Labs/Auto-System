namespace Markwardt.ControlScript;

/// <summary>
/// Tracks which states reach which lists, maps, sets and records, so mutating a container notifies every state that holds it directly or through nested containers.
/// </summary>
internal interface IContainerTracker
{
    /// <summary>
    /// Gets whether structural changes are waiting to be folded into the ownership map.
    /// </summary>
    bool HasPending { get; }

    /// <summary>
    /// Makes a state own the containers reachable from its initial value.
    /// </summary>
    /// <param name="owner">The state.</param>
    /// <param name="value">The value it holds.</param>
    void AddRoot(StateCell owner, ScriptValue value);

    /// <summary>
    /// Moves a state's ownership from the containers of its old value to those of its new value.
    /// </summary>
    /// <param name="owner">The state.</param>
    /// <param name="old">The old value.</param>
    /// <param name="value">The new value.</param>
    void Replace(StateCell owner, ScriptValue old, ScriptValue value);

    /// <summary>
    /// Folds structural changes into the ownership map: containers added to an owned container become owned too, and removed ones are released. Cheap when nothing changed.
    /// </summary>
    void Sync();
}

/// <summary>
/// The default tracker. Ownership is counted per incoming edge, so a container reachable by two paths stays owned until both are gone, and a mutation only needs a
/// lookup of the container, not a walk of the state's value.
/// </summary>
internal sealed class ContainerTracker : IContainerTracker
{
    /// <summary>
    /// Creates a tracker.
    /// </summary>
    public ContainerTracker()
        => handler = OnChanged;

    private readonly Dictionary<MutableValue, ContainerEntry> entries = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<MutableValue> pending = new(ReferenceEqualityComparer.Instance);
    private readonly Action<MutableValue> handler;

    /// <inheritdoc />
    public bool HasPending => pending.Count > 0;

    /// <inheritdoc />
    public void AddRoot(StateCell owner, ScriptValue value)
    {
        if (value is MutableValue container)
        {
            AddEdge(owner, container);
        }
    }

    /// <inheritdoc />
    public void Replace(StateCell owner, ScriptValue old, ScriptValue value)
    {
        if (value is MutableValue added)
        {
            AddEdge(owner, added);
        }

        if (old is MutableValue removed)
        {
            RemoveEdge(owner, removed);
        }
    }

    /// <inheritdoc />
    public void Sync()
    {
        while (pending.Count > 0)
        {
            MutableValue[] batch = [.. pending];
            pending.Clear();
            foreach (MutableValue container in batch)
            {
                if (!entries.TryGetValue(container, out ContainerEntry? entry))
                {
                    continue;
                }

                HashSet<MutableValue> current = ChildrenOf(container);
                MutableValue[] added = [.. current.Where(child => !entry.Children.Contains(child))];
                MutableValue[] removed = [.. entry.Children.Where(child => !current.Contains(child))];
                entry.Children = current;
                StateCell[] owners = [.. entry.Owners.Keys];
                foreach (StateCell owner in owners)
                {
                    foreach (MutableValue child in added)
                    {
                        AddEdge(owner, child);
                    }

                    foreach (MutableValue child in removed)
                    {
                        RemoveEdge(owner, child);
                    }
                }
            }
        }
    }

    private void AddEdge(StateCell owner, MutableValue container)
    {
        ScriptException.EnsureStack();
        if (!entries.TryGetValue(container, out ContainerEntry? entry))
        {
            entry = new ContainerEntry { Children = ChildrenOf(container) };
            entries[container] = entry;
            container.Changed += handler;
        }

        entry.Owners.TryGetValue(owner, out int count);
        entry.Owners[owner] = count + 1;
        if (count > 0)
        {
            return;
        }

        foreach (MutableValue child in entry.Children)
        {
            AddEdge(owner, child);
        }
    }

    private void RemoveEdge(StateCell owner, MutableValue container)
    {
        ScriptException.EnsureStack();
        if (!entries.TryGetValue(container, out ContainerEntry? entry) || !entry.Owners.TryGetValue(owner, out int count))
        {
            return;
        }

        if (count > 1)
        {
            entry.Owners[owner] = count - 1;
            return;
        }

        entry.Owners.Remove(owner);
        foreach (MutableValue child in entry.Children)
        {
            RemoveEdge(owner, child);
        }

        if (entry.Owners.Count == 0)
        {
            entries.Remove(container);
            container.Changed -= handler;
            pending.Remove(container);
        }
    }

    private void OnChanged(MutableValue container)
    {
        if (!entries.TryGetValue(container, out ContainerEntry? entry))
        {
            return;
        }

        pending.Add(container);
        ScriptException? violation = null;
        foreach (StateCell owner in entry.Owners.Keys.ToArray())
        {
            try
            {
                owner.NotifyMutated();
            }
            catch (ScriptException exception)
            {
                violation ??= exception;
            }
        }

        if (violation is not null)
        {
            throw violation;
        }
    }

    private HashSet<MutableValue> ChildrenOf(MutableValue container)
    {
        HashSet<MutableValue> children = new(ReferenceEqualityComparer.Instance);
        switch (container)
        {
            case ListValue list:
                foreach (ScriptValue item in list.Items)
                {
                    if (item is MutableValue child)
                    {
                        children.Add(child);
                    }
                }

                break;
            case MapValue map:
                foreach (ScriptValue item in map.Entries.Values)
                {
                    if (item is MutableValue child)
                    {
                        children.Add(child);
                    }
                }

                break;
            case SetValue set:
                foreach (ScriptValue item in set.Items)
                {
                    if (item is MutableValue child)
                    {
                        children.Add(child);
                    }
                }

                break;
            case RecordValue record:
                for (int index = 0; index < record.Type.Fields.Count; index++)
                {
                    if (record.GetAt(index) is MutableValue child)
                    {
                        children.Add(child);
                    }
                }

                break;
        }

        return children;
    }
}
