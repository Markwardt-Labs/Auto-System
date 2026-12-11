namespace Markwardt.ControlScript;

/// <summary>
/// A <c>service</c> entity: a long-running task started with the instance, restarted after a failure when declared with <c>restart</c>, and cancelled when the instance stops.
/// </summary>
internal sealed class ServiceEntity : IEntityRuntime
{
    /// <summary>
    /// Creates a service entity that is not yet running.
    /// </summary>
    /// <param name="context">The hosting instance.</param>
    /// <param name="definition">The definition.</param>
    /// <param name="restartDelay">The evaluated delay before a restart.</param>
    /// <param name="current">Finds the current definition by name, so a restart runs the code of the newest version.</param>
    public ServiceEntity(IEntityContext context, ServiceDefinition definition, TimeSpan restartDelay, Func<string, ServiceDefinition?> current)
    {
        this.context = context;
        Definition = definition;
        RestartDelay = restartDelay;
        this.current = current;
        Runner = new IServiceRunner.Factory(context.Scheduler, context.Clock, context.Graph).Create(new ServiceOptions { Name = definition.Name, Restarts = definition.Syntax.HasRestart, RestartDelay = restartDelay }, Run);
    }

    private readonly IEntityContext context;
    private readonly Func<string, ServiceDefinition?> current;
    private readonly IEntityFunctions functions = new EntityFunctions();

    /// <summary>
    /// Gets the definition the service was created from.
    /// </summary>
    public ServiceDefinition Definition { get; }

    /// <summary>
    /// Gets the delay before a restart.
    /// </summary>
    public TimeSpan RestartDelay { get; }

    /// <summary>
    /// Gets the runner that supervises the body.
    /// </summary>
    public IServiceRunner Runner { get; }

    /// <inheritdoc />
    public string Kind => "Service";

    /// <inheritdoc />
    public string Name => Definition.Name;

    /// <inheritdoc />
    public bool IsRunning => Runner.IsRunning;

    /// <inheritdoc />
    public ScriptValue GetMember(string name)
        => name switch
        {
            "Start" => functions.Create("Start", Runner.Start),
            "Stop" => functions.Create("Stop", Runner.Stop),
            "IsRunning" => ConditionValue.Of(Runner.IsRunning),
            "Restarts" => new IntegerValue(Runner.Restarts),
            _ => throw ScriptException.ReferenceError($"The service {Name} has no member '{name}'; it has Start, Stop, IsRunning and Restarts"),
        };

    /// <inheritdoc />
    public void Launch()
        => Runner.Start();

    /// <inheritdoc />
    public ValueTask Stop(CancellationToken cancellation = default)
        => Runner.Stop(cancellation);

    /// <inheritdoc />
    public void Dispose()
        => Runner.Dispose();

    private async ValueTask Run(CancellationToken cancellation = default)
    {
        ServiceDefinition definition = current(Name) ?? Definition;
        using IDisposable scope = context.Enter();
        await context.Evaluator.Run(definition.Syntax.Body, definition.Scope, $"service {Name}", cancellation);
    }
}
