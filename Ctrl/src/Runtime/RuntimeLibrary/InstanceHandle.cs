namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Instance</c> handle a script holds: a view of another instance whose <c>Status</c> is reactive in the holder's graph.
/// </summary>
internal sealed class InstanceHandle : HandleValue, IDisposable
{
    /// <summary>
    /// Creates a handle. Call it from a script slice: it creates a state cell in the holder's graph.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="graph">The graph of the holding instance.</param>
    /// <param name="scheduler">The scheduler of the holding instance.</param>
    public InstanceHandle(IInstance instance, IReactiveGraph graph, IInstanceScheduler scheduler)
    {
        Instance = instance;
        this.scheduler = scheduler;
        status = graph.CreateState($"Instance {instance.Id}.Status", Member(instance.Status));
        instance.Changed += OnChanged;
    }

    private readonly IInstanceScheduler scheduler;
    private readonly IStateCell status;

    /// <inheritdoc />
    public override string TypeName => "Instance";

    /// <summary>
    /// Gets the instance.
    /// </summary>
    public IInstance Instance { get; }

    /// <summary>
    /// Gets the reactive status member.
    /// </summary>
    public ScriptValue Status => status.Value;

    /// <inheritdoc />
    public void Dispose()
        => Instance.Changed -= OnChanged;

    private ScriptValue Member(InstanceStatus value)
        => BuiltinEnumerations.Others.First(enumeration => enumeration.Name == "InstanceStatus").Member(value == InstanceStatus.Stopping ? "Running" : value.ToString());

    private void OnChanged(IInstance changed)
    {
        ScriptValue next = Member(changed.Status);
        scheduler.Post(() => status.Assign(next));
    }
}
