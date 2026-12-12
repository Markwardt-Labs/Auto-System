namespace Markwardt.ControlScript;

/// <summary>
/// A node-property binding: a pure expression that is re-evaluated when the states it reads change, with a callback that receives the new value after the batch ends,
/// once per batch and only when the value changed.
/// </summary>
internal interface IBinding : IDisposable
{
    /// <summary>
    /// Gets the binding name, such as the node and property.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the current value, brought up to date first. This is how a node reads its initial value.
    /// </summary>
    /// <exception cref="ScriptException">The expression threw.</exception>
    ScriptValue Value { get; }
}

/// <summary>
/// The default binding.
/// </summary>
internal sealed class Binding : IBinding, IReactiveObserver, IScheduledWork
{
    /// <summary>
    /// Creates a binding and evaluates it once to establish its dependencies; the initial value is read with <see cref="Value"/> and is not passed to the callback.
    /// </summary>
    /// <param name="context">The reactive context.</param>
    /// <param name="name">The binding name.</param>
    /// <param name="compute">The pure expression.</param>
    /// <param name="apply">Receives each new value after the batch that changed it.</param>
    /// <param name="failed">Receives the error when the expression throws on re-evaluation, or <see langword="null" /> to ignore errors.</param>
    public Binding(IReactiveContext context, string name, Func<ScriptValue> compute, Action<ScriptValue> apply, Action<Exception>? failed)
    {
        this.context = context;
        this.apply = apply;
        this.failed = failed;
        Name = name;
        Order = context.NextOrder();
        derived = new DerivedCell(context, name, () => Slot.From(compute()));
        derived.AddObserver(this);
        applied = derived.Version;
    }

    private readonly IReactiveContext context;
    private readonly DerivedCell derived;
    private readonly Action<ScriptValue> apply;
    private readonly Action<Exception>? failed;
    private long applied;
    private bool disposed;

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public long Order { get; }

    /// <inheritdoc />
    public bool IsBinding => true;

    /// <inheritdoc />
    public ScriptValue Value => derived.Value;

    /// <inheritdoc />
    public IEnumerable<string> DependencyNames => [Name];

    /// <inheritdoc />
    public void Invalidate()
        => context.Schedule(this);

    /// <inheritdoc />
    public void Run()
    {
        if (disposed)
        {
            return;
        }

        derived.Refresh();
        if (derived.Version == applied)
        {
            return;
        }

        applied = derived.Version;
        try
        {
            apply(derived.Value);
        }
        catch (Exception exception)
        {
            failed?.Invoke(exception);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        derived.RemoveObserver(this);
        context.Unschedule(this);
    }
}
