namespace Markwardt.ControlScript;

/// <summary>
/// A state cell the host layer can observe: it raises <see cref="Changed"/> after every change and accepts restored values without echoing them back.
/// </summary>
internal interface IObservableStateCell : IStateCell
{
    /// <summary>
    /// Raised after the value changed, including when a list, map, set or record it holds was mutated, on the scheduler. Not raised by <see cref="Restore(ScriptValue)"/>.
    /// </summary>
    event Action<IObservableStateCell>? Changed;

    /// <summary>
    /// Assigns a value that came from storage: dependents are notified but <see cref="Changed"/> is not raised, so it is not written straight back.
    /// </summary>
    /// <param name="value">The restored value.</param>
    void Restore(ScriptValue value);
}

/// <summary>
/// The default state cell.
/// </summary>
internal sealed class StateCell : IObservableStateCell, IReactiveSource
{
    /// <summary>
    /// Creates a cell.
    /// </summary>
    /// <param name="context">The reactive context.</param>
    /// <param name="name">The state name.</param>
    /// <param name="initial">The initial value.</param>
    public StateCell(IReactiveContext context, string name, ScriptValue initial)
    {
        this.context = context;
        Name = name;
        value = Slot.From(initial);
        context.Containers.AddRoot(this, initial);
    }

    private readonly IReactiveContext context;
    private readonly HashSet<IReactiveObserver> observers = [];
    private Slot value;
    private long version;
    private bool silent;

    /// <inheritdoc />
    public event Action<IObservableStateCell>? Changed;

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public long Version => version;

    /// <inheritdoc />
    public ScriptValue Value
    {
        get
        {
            context.RecordRead(this);
            return value.Value!;
        }
    }

    /// <inheritdoc />
    public Slot ReadSlot()
    {
        context.RecordRead(this);
        return value;
    }

    /// <inheritdoc />
    public void AssignSlot(Slot newValue)
        => Apply(newValue, false);

    /// <inheritdoc />
    public void Assign(ScriptValue newValue)
        => Apply(Slot.From(newValue), false);

    /// <inheritdoc />
    public void Restore(ScriptValue newValue)
        => Apply(Slot.From(newValue), true);

    /// <inheritdoc />
    public void Refresh()
    {
    }

    /// <inheritdoc />
    public void AddObserver(IReactiveObserver observer)
        => observers.Add(observer);

    /// <inheritdoc />
    public void RemoveObserver(IReactiveObserver observer)
        => observers.Remove(observer);

    /// <summary>
    /// Called by the container tracker when a list, map, set or record this state reaches was mutated.
    /// </summary>
    /// <exception cref="ScriptException">The mutation happened inside a binding (<c>ValueError</c>) or inside an effect that reads this state (<c>CycleError</c>); the notification is delivered first.</exception>
    internal void NotifyMutated()
    {
        ScriptException? violation = context.Validate(this);
        Notify();
        if (violation is not null)
        {
            throw violation;
        }
    }

    private void Apply(Slot newValue, bool isRestore)
    {
        if (value.IsSamePrimitive(newValue))
        {
            return;
        }

        ScriptException? violation = context.Validate(this);
        if (violation is not null)
        {
            throw violation;
        }

        context.Containers.Sync();
        Slot old = value;
        value = newValue;
        context.Containers.Replace(this, old.Reference ?? NullValue.Instance, newValue.Reference ?? NullValue.Instance);
        silent = isRestore;
        Notify();
    }

    private void Notify()
    {
        version++;
        context.NoteChange();
        foreach (IReactiveObserver observer in observers)
        {
            observer.Invalidate();
        }

        bool quiet = silent;
        silent = false;
        if (!quiet)
        {
            Changed?.Invoke(this);
        }
    }
}
