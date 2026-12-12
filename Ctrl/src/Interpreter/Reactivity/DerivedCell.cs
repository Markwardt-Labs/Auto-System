namespace Markwardt.ControlScript;

/// <summary>
/// The default derived cell: lazy, cached and pure. While nothing observes it, it holds no subscriptions and validates its cache by comparing dependency versions, so an
/// unused derived value never keeps itself or its sources alive; while observed, dependencies push invalidation to it.
/// </summary>
/// <param name="context">The reactive context.</param>
/// <param name="name">The derived name.</param>
/// <param name="compute">Computes the value from states and other derived values.</param>
internal sealed class DerivedCell(IReactiveContext context, string name, Func<Slot> compute) : IDerivedCell, IReactiveSource, IReactiveObserver
{
    private readonly HashSet<IReactiveObserver> observers = [];
    private readonly DependencySet dependencies = new();
    private Slot value;
    private Exception? error;
    private bool hasValue;
    private bool dirty;
    private bool refreshing;
    private long version;
    private long checkedAt = -1;

    /// <inheritdoc />
    public string Name { get; } = name;

    /// <inheritdoc />
    public long Version => version;

    /// <inheritdoc />
    public ScriptValue Value
    {
        get
        {
            Refresh();
            context.RecordRead(this);
            return error is null ? value.Value! : throw error;
        }
    }

    /// <inheritdoc />
    public Slot ReadSlot()
    {
        Refresh();
        context.RecordRead(this);
        return error is null ? value : throw error;
    }

    /// <inheritdoc />
    public void Refresh()
    {
        if (refreshing)
        {
            context.BeginCompute(this).Dispose();
            throw context.CycleError([Name, Name]);
        }

        refreshing = true;
        try
        {
            if (!hasValue || !IsFresh())
            {
                Recompute();
            }
        }
        finally
        {
            refreshing = false;
        }
    }

    /// <inheritdoc />
    public void AddObserver(IReactiveObserver observer)
    {
        if (observers.Count == 0)
        {
            Refresh();
        }

        if (observers.Add(observer) && observers.Count == 1)
        {
            dependencies.Subscribe(this);
            dirty = false;
        }
    }

    /// <inheritdoc />
    public void RemoveObserver(IReactiveObserver observer)
    {
        if (observers.Remove(observer) && observers.Count == 0)
        {
            dependencies.Unsubscribe(this);
        }
    }

    /// <inheritdoc />
    public void Invalidate()
    {
        if (dirty)
        {
            return;
        }

        dirty = true;
        foreach (IReactiveObserver observer in observers)
        {
            observer.Invalidate();
        }
    }

    private bool IsFresh()
    {
        if (observers.Count > 0 && !dirty)
        {
            return true;
        }

        if (observers.Count == 0 && checkedAt == context.Version)
        {
            return true;
        }

        if (dependencies.HasChanged())
        {
            return false;
        }

        dirty = false;
        checkedAt = context.Version;
        return true;
    }

    private void Recompute()
    {
        context.Containers.Sync();
        TrackingFrame frame = new(Name, true, true, null);
        Slot next = default;
        Exception? failure = null;
        using (context.BeginCompute(this))
        {
            using (context.Enter(frame))
            {
                try
                {
                    next = compute();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            }
        }

        frame.Close();
        dependencies.Replace(frame.Reads, observers.Count > 0 ? this : null);
        if (failure is not null || error is not null || !hasValue || !value.IsSamePrimitive(next))
        {
            version++;
        }

        value = next;
        error = failure;
        hasValue = true;
        dirty = false;
        checkedAt = context.Version;
    }
}
